namespace Battleships.Engine.Assets;

/// <summary>Finds files that the build copied from assets/content.</summary>
public static class ContentPath
{
    private static readonly string Root = Path.Combine(AppContext.BaseDirectory, "assets");

    /// <param name="relativePath">Path inside assets/content, such as "models/ship.glb".</param>
    public static string Resolve(string relativePath)
    {
        var path = Path.Combine(Root, relativePath);
        return File.Exists(path) ? path : throw new FileNotFoundException("Game asset not found", path);
    }
}
