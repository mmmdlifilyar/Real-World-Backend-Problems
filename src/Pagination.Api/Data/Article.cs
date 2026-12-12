namespace Pagination.Api.Data;

public sealed class Article
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public required string Summary { get; set; }
    public DateTime PublishedAtUtc { get; set; }
}
