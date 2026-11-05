namespace EnterpriseWebLibrary.TewlContrib;

public static class PathTools {
	/// <summary>
	/// Normalizes the path to use forward slashes. On Linux, this is a no-op since forward slash is the native separator.
	/// </summary>
	public static string NormalizePath( string path ) => path.Replace( Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar );

	/// <summary>
	/// Returns a relative path from one path to another.
	/// </summary>
	/// <param name="relativeTo">The base path used to calculate the relative path.</param>
	/// <param name="path">The path to make relative.</param>
	public static string GetRelativePath( string relativeTo, string path ) => NormalizePath( Path.GetRelativePath( relativeTo, path ) );
}