using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using Idempotency.Api.Contracts;
using Idempotency.Api.Data;
using Idempotency.Api.Gateways;
using Idempotency.Api.Models;
using Microsoft.EntityFrameworkCore;

namespace Idempotency.Api.Services;

public sealed class PaymentService(
    IDbContextFactory<PaymentsDbContext> dbFactory,
    IPaymentGateway gateway)
{
    public async Task<CreatePaymentResult> CreateAsync(
        CreatePaymentRequest request,
        string? idempotencyKey,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(idempotencyKey) || idempotencyKey.Length > 100)
            return new(StatusCodes.Status400BadRequest, null,
                "Idempotency-Key header tələb olunur və 100 simvoldan uzun ola bilməz.");

        var currency = request.Currency.Trim().ToUpperInvariant();
        var fingerprint = CreateFingerprint(request.Amount, currency);

        await using (var lookupDb = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            var existing = await FindAsync(
                lookupDb, request.CustomerId, idempotencyKey, cancellationToken);

            if (existing is not null)
            {
                var replay = ValidateReplay(existing, fingerprint);
                if (replay is not null)
                    return replay;

                if (existing.Status != PaymentStatus.Pending)
                    return ToResult(existing);

                // Pending təkrar cəhdi eyni gateway açarı ilə davam edir.
                // Bu yalnız gateway həmin açar üçün idempotency təmin edirsə təhlükəsizdir.
                return await CompletePendingAsync(existing.Id, request, currency,
                    idempotencyKey, cancellationToken);
            }
        }

        var payment = new Payment
        {
            CustomerId = request.CustomerId,
            Amount = request.Amount,
            Currency = currency,
            IdempotencyKey = idempotencyKey,
            RequestFingerprint = fingerprint,
            Status = PaymentStatus.Pending,
            CreatedAtUtc = DateTime.UtcNow
        };

        await using (var writeDb = await dbFactory.CreateDbContextAsync(cancellationToken))
        {
            writeDb.Payments.Add(payment);
            try
            {
                await writeDb.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                // Eyni key üçün paralel sorğulardan biri unique index-i qazanıb.
                await using var retryDb = await dbFactory.CreateDbContextAsync(cancellationToken);
                var winner = await FindAsync(
                    retryDb, request.CustomerId, idempotencyKey, cancellationToken);
                if (winner is null)
                    throw;

                var replay = ValidateReplay(winner, fingerprint);
                if (replay is not null)
                    return replay;

                if (winner.Status != PaymentStatus.Pending)
                    return ToResult(winner);

                return await CompletePendingAsync(winner.Id, request, currency,
                    idempotencyKey, cancellationToken);
            }
        }

        return await CompletePendingAsync(payment.Id, request, currency,
            idempotencyKey, cancellationToken);
    }

    private async Task<CreatePaymentResult> CompletePendingAsync(
        int paymentId,
        CreatePaymentRequest request,
        string currency,
        string idempotencyKey,
        CancellationToken cancellationToken)
    {
        GatewayPaymentResult gatewayResult;
        try
        {
            gatewayResult = await gateway.ChargeAsync(
                request.CustomerId, request.Amount, currency, idempotencyKey, cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch
        {
            // Timeout zamanı gateway charge etmiş ola bilər. Pending saxlanır;
            // müştəri eyni key ilə təkrar göndərərək gateway nəticəsini bərpa edə bilər.
            return new(StatusCodes.Status202Accepted,
                new PaymentResponse(paymentId, PaymentStatus.Pending, null));
        }

        await using var resultDb = await dbFactory.CreateDbContextAsync(cancellationToken);
        var payment = await resultDb.Payments.SingleAsync(x => x.Id == paymentId, cancellationToken);
        payment.Status = gatewayResult.Succeeded ? PaymentStatus.Succeeded : PaymentStatus.Failed;
        payment.GatewayTransactionId = gatewayResult.TransactionId;
        await resultDb.SaveChangesAsync(cancellationToken);

        return ToResult(payment);
    }

    private static async Task<Payment?> FindAsync(
        PaymentsDbContext db,
        int customerId,
        string idempotencyKey,
        CancellationToken cancellationToken) =>
        await db.Payments.SingleOrDefaultAsync(
            x => x.CustomerId == customerId && x.IdempotencyKey == idempotencyKey,
            cancellationToken);

    private static CreatePaymentResult? ValidateReplay(Payment existing, string fingerprint)
    {
        if (existing.RequestFingerprint == fingerprint)
            return null;

        return new(StatusCodes.Status409Conflict, null,
            "Bu Idempotency-Key əvvəl fərqli məbləğ və ya valyuta ilə istifadə olunub.");
    }

    private static CreatePaymentResult ToResult(Payment payment)
    {
        var statusCode = payment.Status switch
        {
            PaymentStatus.Succeeded => StatusCodes.Status200OK,
            PaymentStatus.Failed => StatusCodes.Status402PaymentRequired,
            _ => StatusCodes.Status202Accepted
        };

        return new(statusCode,
            new PaymentResponse(payment.Id, payment.Status, payment.GatewayTransactionId));
    }

    private static string CreateFingerprint(decimal amount, string currency)
    {
        var normalizedAmount = amount.ToString("0.00", CultureInfo.InvariantCulture);
        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"{normalizedAmount}|{currency}"));
        return Convert.ToHexString(bytes);
    }
}
