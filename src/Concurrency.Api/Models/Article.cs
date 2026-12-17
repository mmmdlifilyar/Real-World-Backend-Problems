namespace Concurrency.Api.Models;

public sealed class Article
{
    public int Id { get; set; }
    public required string Title { get; set; }
    public int Version { get; set; } = 1;
}
