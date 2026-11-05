using EnterpriseWebLibrary.TewlContrib;
using Microsoft.CodeAnalysis.CSharp;
using Tewl.IO;

namespace EnterpriseWebLibrary.DevelopmentUtility.CodeGeneration;

static class CodeGenerationStatics {
	public static void UpdateGeneratedFiles(
		string destinationFolderPath, string stagingParentFolderPath, Action<string> fileGenerator, Func<string, bool>? preservationPredicate = null ) {
		var stagingFolderPath = EwlStatics.CombinePaths( stagingParentFolderPath, "Staging" );
		IoMethods.DeleteFolder( stagingFolderPath );
		Directory.CreateDirectory( stagingFolderPath );
		try {
			fileGenerator( stagingFolderPath );

			Directory.CreateDirectory( destinationFolderPath );
			var generatedFilePaths = new HashSet<string>( OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal );
			foreach( var sourceFilePath in IoMethods.GetFilePathsInFolder( stagingFolderPath, searchOption: SearchOption.AllDirectories ) ) {
				var relativePath = PathTools.GetRelativePath( stagingFolderPath, sourceFilePath );
				var destinationFilePath = EwlStatics.CombinePaths( destinationFolderPath, relativePath );
				Directory.CreateDirectory( Path.GetDirectoryName( destinationFilePath )! );
				ExceptionHandlingTools.Retry(
					() => {
						if( !File.Exists( destinationFilePath ) ) {
							File.Move( sourceFilePath, destinationFilePath );
							return;
						}
						if( File.ReadAllBytes( sourceFilePath ).SequenceEqual( File.ReadAllBytes( destinationFilePath ) ) )
							return;
						File.Replace( sourceFilePath, destinationFilePath, null );
					},
					$"""Failed to update the generated file at "{destinationFilePath}".""",
					retryIntervalMs: 100 );

				generatedFilePaths.Add( relativePath );
			}

			deleteRemnants( destinationFolderPath );

			void deleteRemnants( string folderPath ) {
				foreach( var path in Directory.GetFileSystemEntries( folderPath ) ) {
					var relativePath = PathTools.GetRelativePath( destinationFolderPath, path );
					if( preservationPredicate?.Invoke( relativePath ) == true )
						continue;

					if( Directory.Exists( path ) ) {
						deleteRemnants( path );
						if( !Directory.EnumerateFileSystemEntries( path ).Any() )
							IoMethods.DeleteFolder( path );
					}
					else if( !generatedFilePaths.Contains( relativePath ) )
						IoMethods.DeleteFile( path );
				}
			}
		}
		finally {
			IoMethods.DeleteFolder( stagingFolderPath );
		}
	}

	public static void AddSummaryDocComment( TextWriter writer, string text ) {
		if( text.Length == 0 )
			return;
		text = text.Replace( writer.NewLine, writer.NewLine + "/// " );
		writer.WriteLine( "/// <summary>" );
		writer.WriteLine( "/// " + text );
		writer.WriteLine( "/// </summary>" );
	}

	public static void AddParamDocComment( TextWriter writer, string name, string description ) {
		writer.WriteLine( "/// <param name=\"" + name + "\">" + description + "</param>" );
	}

	public static void AddGeneratedCodeUseOnlyComment( TextWriter writer ) {
		AddSummaryDocComment( writer, "Auto-generated code use only." );
	}

	public static string EscapeForLiteral( this string value ) => SymbolDisplay.FormatLiteral( value, true )[ 1..^1 ];
}