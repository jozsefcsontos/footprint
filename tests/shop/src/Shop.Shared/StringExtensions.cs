namespace Shop.Shared;

public static class StringExtensions
{
    public static string Slug(this string value) => value.Trim().ToLowerInvariant();
}
