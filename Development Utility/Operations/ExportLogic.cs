using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Xml.Linq;
using EnterpriseWebLibrary.Configuration;
using EnterpriseWebLibrary.Configuration.InstallationStandard;
using EnterpriseWebLibrary.DevelopmentUtility.Configuration.Packaging;
using EnterpriseWebLibrary.EnterpriseWebFramework;
using EnterpriseWebLibrary.InstallationSupportUtility;
using EnterpriseWebLibrary.InstallationSupportUtility.InstallationModel;
using EnterpriseWebLibrary.IO;
using NodaTime.Text;
using Serilog;
using Tewl.IO;

namespace EnterpriseWebLibrary.DevelopmentUtility.Operations;

class ExportLogic: Operation {
	private const string nuGetTargetFramework = "net10.0";
	private const string sqlitePackageSuffix = "Sqlite";
	private static readonly Operation instance = new ExportLogic();

	internal static PackagingConfiguration GetPackagingConfiguration( DevelopmentInstallation installation ) {
		var filePath = EwlStatics.CombinePaths(
			installation.ExistingInstallationLogic.RuntimeConfiguration.ConfigurationFolderPath,
			InstallationConfiguration.InstallationConfigurationFolderName,
			InstallationConfiguration.InstallationsFolderName,
			"Packaging" + FileExtensions.Xml );
		return File.Exists( filePath )
			       ? XmlOps.DeserializeFromFile<PackagingConfiguration>( filePath, false )
			       : new PackagingConfiguration
				       {
					       SystemName = installation.ExistingInstallationLogic.RuntimeConfiguration.SystemName,
					       SystemShortName = installation.ExistingInstallationLogic.RuntimeConfiguration.SystemShortName
				       };
	}

	internal static IReadOnlyCollection<( string id, IReadOnlyList<byte[]> packages )> CreateEwlNuGetPackages(
		DevelopmentInstallation installation, PackagingConfiguration packagingConfiguration, bool useDebugAssembly, string outputFolderPath,
		IEnumerable<bool?> prereleaseValues ) {
		var now = DateTime.Now;
		var packages = new List<( string, IReadOnlyList<byte[]> )>();

		var mainId = packagingConfiguration.SystemShortName;
		var mainProjectPath = installation.SystemIsTewl() ? AppStatics.TewlProjectPath : EwlStatics.CoreProjectName;
		var mainPackages = prereleaseValues.Select( prerelease => {
				var localExportDateAndTime = prerelease.HasValue ? (DateTime?)null : now;

				IoMethods.ExecuteWithTempFolder( folderPath => {
					TewlContrib.ProcessTools.RunProgram(
						"dotnet",
						"build \"{0}\" --configuration {1} --no-restore".FormatWith(
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, mainProjectPath ),
							useDebugAssembly ? "Debug" : "Release" ),
						"",
						true );
					foreach( var fileName in new[] { "dll", "pdb", "xml" }.Select( i => ( installation.SystemIsTewl() ? "Tewl." : "EnterpriseWebLibrary." ) + i ) )
						IoMethods.CopyFile(
							EwlStatics.CombinePaths(
								installation.GeneralLogic.Path,
								mainProjectPath,
								ConfigurationStatics.GetProjectOutputFolderPath( useDebugAssembly ),
								fileName ),
							EwlStatics.CombinePaths( folderPath, "lib/{0}".FormatWith( nuGetTargetFramework ), fileName ) );

					var manifestPath = EwlStatics.CombinePaths( folderPath, "Package.nuspec" );
					using( var writer = IoMethods.GetTextWriterForWrite( manifestPath, false ) )
						writeNuGetPackageManifest(
							writer,
							installation,
							mainId,
							mainId,
							"",
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, mainProjectPath, Path.GetFileName( mainProjectPath ) + ".csproj" ),
							prerelease,
							localExportDateAndTime );

					Log.Information(
						TewlContrib.ProcessTools.RunProgram(
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, "Solution Files/nuget" ),
							"pack \"" + manifestPath + "\" -OutputDirectory \"" + outputFolderPath + "\"",
							"",
							true ) );
				} );

				return File.ReadAllBytes(
					EwlStatics.CombinePaths(
						outputFolderPath,
						EwlNuGetPackageSpecificationStatics.GetNuGetPackageFileName(
							mainId,
							installation.CurrentMajorVersion,
							!prerelease.HasValue || prerelease.Value ? installation.NextBuildNumber : null,
							localExportDateAndTime: localExportDateAndTime ) ) );
			} )
			.MaterializeAsList();
		packages.Add( ( mainId, mainPackages ) );

		if( !installation.SystemIsTewl() ) {
			var duId = mainId + ".DevelopmentUtility";
			var duPackages = prereleaseValues.Select( prerelease => {
					var localExportDateAndTime = prerelease.HasValue ? (DateTime?)null : now;

					IoMethods.ExecuteWithTempFolder( folderPath => {
						var toolsFolderPath = EwlStatics.CombinePaths( folderPath, $"tools/{nuGetTargetFramework}/any" );

						const string duProjectAndFolderName = "Development Utility";
						publishApp(
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, duProjectAndFolderName ),
							EwlStatics.CombinePaths( toolsFolderPath, duProjectAndFolderName ) );

						// Delete these unused large files to keep the NuGet package smaller.
						IoMethods.DeleteFile( EwlStatics.CombinePaths( toolsFolderPath, duProjectAndFolderName, "Aspose.PDF.dll" ) );
						IoMethods.DeleteFile( EwlStatics.CombinePaths( toolsFolderPath, duProjectAndFolderName, "Aspose.Words.dll" ) );
						IoMethods.DeleteFile( EwlStatics.CombinePaths( toolsFolderPath, duProjectAndFolderName, "Aspose.Words.Pdf2Word.dll" ) );

						packageGeneralFiles( installation, toolsFolderPath, false );
						IoMethods.CopyFolder(
							EwlStatics.CombinePaths(
								installation.ExistingInstallationLogic.RuntimeConfiguration.ConfigurationFolderPath,
								InstallationConfiguration.InstallationConfigurationFolderName,
								InstallationConfiguration.InstallationsFolderName,
								!prerelease.HasValue || prerelease.Value ? "Testing" : "Live" ),
							EwlStatics.CombinePaths(
								toolsFolderPath,
								InstallationConfiguration.ConfigurationFolderName,
								InstallationConfiguration.InstallationConfigurationFolderName ),
							false );
						if( File.Exists( installation.ExistingInstallationLogic.RuntimeConfiguration.InstallationSharedConfigurationFilePath ) )
							IoMethods.CopyFile(
								installation.ExistingInstallationLogic.RuntimeConfiguration.InstallationSharedConfigurationFilePath,
								EwlStatics.CombinePaths(
									toolsFolderPath,
									InstallationConfiguration.ConfigurationFolderName,
									InstallationConfiguration.InstallationConfigurationFolderName,
									InstallationConfiguration.InstallationSharedConfigurationFileName ) );

						IoMethods.CopyFolder(
							StaticFile.GetFrameworkStaticFilesFolderPath( installation.ExistingInstallationLogic.RuntimeConfiguration ),
							EwlStatics.CombinePaths( toolsFolderPath, InstallationFileStatics.WebFrameworkStaticFilesFolderName ),
							false );
						IoMethods.DeleteFolder(
							EwlStatics.CombinePaths( toolsFolderPath, InstallationFileStatics.WebFrameworkStaticFilesFolderName, AppStatics.StaticFileLogicFolderName ) );

						using( var writer = IoMethods.GetTextWriterForWrite(
							      EwlStatics.CombinePaths( toolsFolderPath, "DotnetToolSettings" + FileExtensions.Xml ),
							      false ) ) {
							writer.WriteLine( """<?xml version="1.0" encoding="utf-8"?>""" );
							writer.WriteLine( """<DotNetCliTool Version="1">""" );
							writer.WriteLine( "<Commands>" );
							writer.WriteLine(
								$"""<Command Name="{EwlStatics.EwlInitialism.ToLowerInvariant()}" EntryPoint="{duProjectAndFolderName}/EnterpriseWebLibrary.DevelopmentUtility.dll" Runner="dotnet" />""" );
							writer.WriteLine( "</Commands>" );
							writer.WriteLine( "</DotNetCliTool>" );
						}

						var manifestPath = EwlStatics.CombinePaths( folderPath, "Package.nuspec" );
						using( var writer = IoMethods.GetTextWriterForWrite( manifestPath, false ) )
							writeNuGetPackageManifest(
								writer,
								installation,
								"",
								duId,
								duProjectAndFolderName,
								EwlStatics.CombinePaths( installation.GeneralLogic.Path, duProjectAndFolderName, duProjectAndFolderName + ".csproj" ),
								prerelease,
								localExportDateAndTime );

						Log.Information(
							TewlContrib.ProcessTools.RunProgram(
								EwlStatics.CombinePaths( installation.GeneralLogic.Path, "Solution Files/nuget" ),
								"pack \"" + manifestPath + "\" -OutputDirectory \"" + outputFolderPath + "\"",
								"",
								true ) );
					} );

					return File.ReadAllBytes(
						EwlStatics.CombinePaths(
							outputFolderPath,
							EwlNuGetPackageSpecificationStatics.GetNuGetPackageFileName(
								duId,
								installation.CurrentMajorVersion,
								!prerelease.HasValue || prerelease.Value ? installation.NextBuildNumber : null,
								localExportDateAndTime: localExportDateAndTime ) ) );
				} )
				.MaterializeAsList();
			packages.Add( ( duId, duPackages ) );

			var postgresId = mainId + ".Postgres";
			packages.Add(
				( postgresId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.PostgresProviderProjectName,
						"EnterpriseWebLibrary.Postgres",
						postgresId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var mySqlId = mainId + ".MySql";
			packages.Add(
				( mySqlId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.MySqlProviderProjectName,
						"EnterpriseWebLibrary.MySql",
						mySqlId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var oracleDatabaseId = mainId + ".OracleDatabase";
			packages.Add(
				( oracleDatabaseId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.OracleDatabaseProviderProjectName,
						"EnterpriseWebLibrary.OracleDatabase",
						oracleDatabaseId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var sqliteId = mainId + "." + sqlitePackageSuffix;
			packages.Add(
				( sqliteId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.SqliteProviderProjectName,
						"EnterpriseWebLibrary.Sqlite",
						sqliteId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var openIdConnectId = mainId + ".OpenIdConnect";
			packages.Add(
				( openIdConnectId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.OpenIdConnectProviderProjectName,
						"EnterpriseWebLibrary.OpenIdConnect",
						openIdConnectId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var samlId = mainId + ".Saml";
			packages.Add(
				( samlId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.SamlProviderProjectName,
						"EnterpriseWebLibrary.Saml",
						samlId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var pdfId = mainId + ".Pdf";
			packages.Add(
				( pdfId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.PdfProviderProjectName,
						"EnterpriseWebLibrary.Pdf",
						pdfId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );

			var wordId = mainId + ".Word";
			packages.Add(
				( wordId,
					createProviderNuGetPackages(
						installation,
						mainId,
						AppStatics.WordProviderProjectName,
						"EnterpriseWebLibrary.Word",
						wordId,
						now,
						useDebugAssembly,
						outputFolderPath,
						prereleaseValues ) ) );
		}

		return packages;
	}

	private static void publishApp( string projectPath, string outputFolderPath ) {
		TewlContrib.ProcessTools.RunProgram(
			"dotnet",
			$"""
			 publish "{projectPath}" --configuration Release --no-restore --output "{outputFolderPath}"
			 """,
			"",
			true );
	}

	private static IReadOnlyList<byte[]> createProviderNuGetPackages(
		DevelopmentInstallation installation, string mainPackageId, string projectName, string assemblyName, string packageId, DateTime now, bool useDebugAssembly,
		string outputFolderPath, IEnumerable<bool?> prereleaseValues ) =>
		prereleaseValues.Select( prerelease => {
				var localExportDateAndTime = prerelease.HasValue ? (DateTime?)null : now;

				IoMethods.ExecuteWithTempFolder( folderPath => {
					TewlContrib.ProcessTools.RunProgram(
						"dotnet",
						"build \"{0}\" --configuration {1} --no-restore".FormatWith(
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, AppStatics.ProviderProjectFolderName, projectName ),
							useDebugAssembly ? "Debug" : "Release" ),
						"",
						true );
					foreach( var fileName in new[] { "dll", "pdb" }.Select( i => "{0}.{1}".FormatWith( assemblyName, i ) ) )
						IoMethods.CopyFile(
							EwlStatics.CombinePaths(
								installation.GeneralLogic.Path,
								AppStatics.ProviderProjectFolderName,
								projectName,
								ConfigurationStatics.GetProjectOutputFolderPath( useDebugAssembly ),
								fileName ),
							EwlStatics.CombinePaths( folderPath, "lib/{0}".FormatWith( nuGetTargetFramework ), fileName ) );

					var manifestPath = EwlStatics.CombinePaths( folderPath, "Package.nuspec" );
					using( var writer = IoMethods.GetTextWriterForWrite( manifestPath, false ) )
						writeNuGetPackageManifest(
							writer,
							installation,
							mainPackageId,
							packageId,
							"{0} Provider".FormatWith( projectName ),
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, AppStatics.ProviderProjectFolderName, projectName, projectName + ".csproj" ),
							prerelease,
							localExportDateAndTime );

					Log.Information(
						TewlContrib.ProcessTools.RunProgram(
							EwlStatics.CombinePaths( installation.GeneralLogic.Path, "Solution Files/nuget" ),
							"pack \"" + manifestPath + "\" -OutputDirectory \"" + outputFolderPath + "\"",
							"",
							true ) );
				} );

				return File.ReadAllBytes(
					EwlStatics.CombinePaths(
						outputFolderPath,
						EwlNuGetPackageSpecificationStatics.GetNuGetPackageFileName(
							packageId,
							installation.CurrentMajorVersion,
							!prerelease.HasValue || prerelease.Value ? installation.NextBuildNumber : null,
							localExportDateAndTime: localExportDateAndTime ) ) );
			} )
			.MaterializeAsList();

	private static void packageGeneralFiles( DevelopmentInstallation installation, string folderPath, bool includeDatabaseUpdates ) {
		// configuration files
		var configurationFolderSourcePath = installation.ExistingInstallationLogic.RuntimeConfiguration.ConfigurationFolderPath;
		var configurationFolderDestinationPath = EwlStatics.CombinePaths( folderPath, InstallationConfiguration.ConfigurationFolderName );
		IoMethods.CopyFile(
			EwlStatics.CombinePaths( configurationFolderSourcePath, InstallationConfiguration.SystemGeneralConfigurationFileName ),
			EwlStatics.CombinePaths( configurationFolderDestinationPath, InstallationConfiguration.SystemGeneralConfigurationFileName ) );
		var databaseUpdatesFilePath = EwlStatics.CombinePaths( configurationFolderSourcePath, ExistingInstallationLogic.SystemDatabaseUpdatesFileName );
		if( File.Exists( databaseUpdatesFilePath ) && includeDatabaseUpdates )
			IoMethods.CopyFile(
				databaseUpdatesFilePath,
				EwlStatics.CombinePaths( configurationFolderDestinationPath, ExistingInstallationLogic.SystemDatabaseUpdatesFileName ) );

		// other files
		var filesFolderSourcePath = EwlStatics.CombinePaths(
			InstallationFileStatics.GetGeneralFilesFolderPath( installation.GeneralLogic.Path, true ),
			InstallationFileStatics.FilesFolderName );
		if( Directory.Exists( filesFolderSourcePath ) )
			IoMethods.CopyFolder( filesFolderSourcePath, EwlStatics.CombinePaths( folderPath, InstallationFileStatics.FilesFolderName ), false );

		// logic metadata
		using var stream = File.Create( EwlStatics.CombinePaths( folderPath, ExistingInstalledInstallationLogic.LogicMetadataFileName ) );
		JsonSerializer.Serialize(
			stream,
			new ExistingInstalledInstallationLogic.LogicMetadata(
				installation.DevelopmentInstallationLogic.DevelopmentConfiguration.Providers?.Contains( sqlitePackageSuffix ) == true ||
				installation.DevelopmentInstallationLogic.SystemIsEwl ) );
	}

	private static void writeNuGetPackageManifest(
		TextWriter writer, DevelopmentInstallation installation, string mainId, string id, string projectName, string projectFilePath, bool? prerelease,
		DateTime? localExportDateAndTime ) {
		writer.WriteLine( "<?xml version=\"1.0\" encoding=\"utf-8\"?>" );
		writer.WriteLine( "<package xmlns=\"http://schemas.microsoft.com/packaging/2013/05/nuspec.xsd\">" );
		writer.WriteLine( "<metadata>" );
		writer.WriteLine( "<id>" + id + "</id>" );
		writer.WriteLine(
			"<version>" + EwlNuGetPackageSpecificationStatics.GetNuGetPackageVersionString(
				installation.CurrentMajorVersion,
				!prerelease.HasValue || prerelease.Value ? installation.NextBuildNumber : null,
				localExportDateAndTime: localExportDateAndTime ) + "</version>" );
		writer.WriteLine( "<title>" + installation.ExistingInstallationLogic.RuntimeConfiguration.SystemName + projectName.PrependDelimiter( " - " ) + "</title>" );
		writer.WriteLine( "<authors>William Gross, Greg Smalter, Sam Rueby</authors>" );
		writer.WriteLine(
			"<description>The {0} ({1}), together with its tailored infrastructure platform, is a highly opinionated foundation for web-based enterprise software.</description>"
				.FormatWith( EwlStatics.EwlName, EwlStatics.EwlInitialism ) );
		writer.WriteLine( "<projectUrl>http://enterpriseweblibrary.org</projectUrl>" );
		writer.WriteLine( "<license type=\"expression\">MIT</license>" );
		writer.WriteLine( "<requireLicenseAcceptance>false</requireLicenseAcceptance>" );
		writer.WriteLine( "<tags>C# ASP.NET DAL SQL-Server MySQL Oracle</tags>" );
		if( mainId.Length > 0 ) {
			writer.WriteLine( "<dependencies>" );
			writer.WriteLine( "<group targetFramework=\"{0}\">".FormatWith( nuGetTargetFramework ) );
			if( !string.Equals( id, mainId, StringComparison.Ordinal ) )
				writer.WriteLine(
					"<dependency id=\"{0}\" version=\"[{1}]\" />".FormatWith(
						mainId,
						EwlNuGetPackageSpecificationStatics.GetNuGetPackageVersionString(
							installation.CurrentMajorVersion,
							!prerelease.HasValue || prerelease.Value ? installation.NextBuildNumber : null,
							localExportDateAndTime: localExportDateAndTime ) ) );
			foreach( var reference in XElement.Load( projectFilePath ).Descendants( "PackageReference" ) )
				writer.WriteLine( $"""<dependency id="{reference.Attribute( "Include" )!.Value}" version="{reference.Attribute( "Version" )!.Value}" />""" );
			writer.WriteLine( "</group>" );
			writer.WriteLine( "</dependencies>" );
		}
		else
			writer.WriteLine( """<packageTypes><packageType name="DotnetTool" /></packageTypes>""" );
		writer.WriteLine( "</metadata>" );
		writer.WriteLine( "</package>" );
	}

	public static Operation Instance => instance;
	private ExportLogic() {}

	bool Operation.IsValid( Installation installation ) => installation is DevelopmentInstallation;

	void Operation.Execute( Installation genericInstallation, IReadOnlyList<string> arguments, OperationResult operationResult ) {
		var installation = (DevelopmentInstallation)genericInstallation;
		var packagingConfiguration = GetPackagingConfiguration( installation );

		var logicPackagesFolderPath = EwlStatics.CombinePaths( installation.GeneralLogic.Path, "Logic Packages" );
		IoMethods.DeleteFolder( logicPackagesFolderPath );

		// Set up the main (build) object in the build message.
		var build = new InstallationSupportUtility.SystemManagerInterface.Messages.BuildMessage.Build();
		build.SystemName = packagingConfiguration.SystemName;
		build.SystemShortName = packagingConfiguration.SystemShortName;
		build.MajorVersion = installation.CurrentMajorVersion;
		build.BuildNumber = installation.NextBuildNumber;

		bool usingGit() {
			string output;
			try {
				output = TewlContrib.ProcessTools.RunProgram( "git", "rev-parse --is-inside-work-tree", "", true, workingDirectory: installation.GeneralLogic.Path );
			}
			catch {
				return false;
			}
			return string.Equals( output.Trim(), "true", StringComparison.Ordinal );
		}
		if( Directory.Exists( EwlStatics.CombinePaths( installation.GeneralLogic.Path, AppStatics.MercurialRepositoryFolderName ) ) ) {
			var hgOutput = TewlContrib.ProcessTools.RunProgram(
					@"C:\Program Files\TortoiseHg\hg",
					"--debug identify --id \"{0}\"".FormatWith( installation.GeneralLogic.Path ),
					"",
					true )
				.Trim();
			build.ChangesetId = hgOutput.Length == 40 ? hgOutput : "";
		}
		else if( usingGit() )
			build.ChangesetId = TewlContrib.ProcessTools.RunProgram( "git", "rev-parse --verify HEAD", "", true, workingDirectory: installation.GeneralLogic.Path )
				.Trim();
		else
			build.ChangesetId = "";

		const string testProject = UnitTestingInitializationOps.UnitTestProjectName;
		if( File.Exists( EwlStatics.CombinePaths( installation.GeneralLogic.Path, testProject, $"{testProject}.csproj" ) ) ) {
			Log.Information( "Running unit tests." );
			string output;
			try {
				output = TewlContrib.ProcessTools.RunProgram( "dotnet", $"""test "{installation.GeneralLogic.Path}" --no-restore""", "", true );
			}
			catch( Exception e ) {
				if( string.Equals( Environment.GetEnvironmentVariable( "TF_BUILD" ), bool.TrueString, StringComparison.Ordinal ) /* in Azure DevOps pipeline */ )
					output = "##vso[task.logissue type=error]Unit tests failed." + Environment.NewLine + "##vso[task.complete result=SucceededWithIssues]" +
					         Environment.NewLine + e.Message;
				else
					throw new UserCorrectableException( "Unit tests failed.", e );
			}

			Console.WriteLine( Environment.NewLine + Environment.NewLine + output.TrimEnd() + Environment.NewLine + Environment.NewLine );
			Log.Information( "Ran unit tests." );
		}

		var serverSideLogicFolderPath = EwlStatics.CombinePaths( logicPackagesFolderPath, "Server Side Logic" );
		packageWebApps( installation, serverSideLogicFolderPath );
		packageBackgroundServices( installation, serverSideLogicFolderPath );
		packageServerSideConsoleApps( installation, serverSideLogicFolderPath );
		packageGeneralFiles( installation, serverSideLogicFolderPath, true );
		if( installation.ExistingInstallationLogic.RuntimeConfiguration.SystemUsesLegacyEwl == true )
			packageLegacyGeneralFiles( installation, EwlStatics.CombinePaths( serverSideLogicFolderPath, "Legacy" ) );
		build.ServerSideLogicPackage = ZipOps.ZipFolderAsByteArray( serverSideLogicFolderPath );
		operationResult.NumberOfBytesTransferred = build.ServerSideLogicPackage.LongLength;

		// Set up the client side application object in the build message, if necessary.
		if( installation.DevelopmentInstallationLogic.DevelopmentConfiguration.clientSideAppProject != null ) {
			build.ClientSideApp = new InstallationSupportUtility.SystemManagerInterface.Messages.BuildMessage.Build.ClientSideAppType();
			build.ClientSideApp.Name = installation.DevelopmentInstallationLogic.DevelopmentConfiguration.clientSideAppProject.Name;
			build.ClientSideApp.AssemblyName = installation.DevelopmentInstallationLogic.DevelopmentConfiguration.clientSideAppProject.NamespaceAndAssemblyName;
			var clientSideAppFolder = EwlStatics.CombinePaths( logicPackagesFolderPath, "Client Side Application" );
			packageClientSideApp( installation, clientSideAppFolder );
			packageGeneralFiles( installation, clientSideAppFolder, false );
			build.ClientSideApp.Package = ZipOps.ZipFolderAsByteArray( clientSideAppFolder );
			operationResult.NumberOfBytesTransferred += build.ClientSideApp.Package.LongLength;
		}

		// We cannot calculate the logic size until after the package… methods above produce build output for all projects.
		build.LogicSize = AppStatics.NDependIsPresent && !installation.DevelopmentInstallationLogic.SystemIsEwl && !installation.SystemIsTewl()
			                  ? GetLogicSize.GetNDependLocCount( installation, false )
			                  : null;

		// Set up the list of installation objects in the build message.
		build.Installations = [ ];
		foreach( var installationConfigurationFolderPath in Directory.GetDirectories(
			        EwlStatics.CombinePaths(
				        installation.ExistingInstallationLogic.RuntimeConfiguration.ConfigurationFolderPath,
				        InstallationConfiguration.InstallationConfigurationFolderName,
				        InstallationConfiguration.InstallationsFolderName ) ) )
			if( !new[] { InstallationConfiguration.DevelopmentInstallationFolderName, AppStatics.MercurialRepositoryFolderName, AppStatics.GitRepositoryFolderName }
				    .Contains( Path.GetFileName( installationConfigurationFolderPath ) ) ) {
				var buildMessageInstallation = new InstallationSupportUtility.SystemManagerInterface.Messages.BuildMessage.Installation();

				// Do not perform schema validation since the schema file on disk may not match this version of the ISU.
				var installationConfigurationFile = XmlOps.DeserializeFromFile<InstallationStandardConfiguration>(
					EwlStatics.CombinePaths( installationConfigurationFolderPath, InstallationConfiguration.InstallationStandardConfigurationFileName ),
					false );

				buildMessageInstallation.Id = installationConfigurationFile.rsisInstallationId;
				buildMessageInstallation.Name = installationConfigurationFile.installedInstallation.name;
				buildMessageInstallation.ShortName = installationConfigurationFile.installedInstallation.shortName;
				buildMessageInstallation.IsLiveInstallation =
					installationConfigurationFile.installedInstallation.InstallationTypeConfiguration is LiveInstallationConfiguration;

				var packageFolderPath = EwlStatics.CombinePaths( logicPackagesFolderPath, $"{installationConfigurationFile.installedInstallation.name} Configuration" );
				IoMethods.CopyFile(
					EwlStatics.CombinePaths( installationConfigurationFolderPath, InstallationConfiguration.InstallationStandardConfigurationFileName ),
					EwlStatics.CombinePaths( packageFolderPath, InstallationConfiguration.InstallationStandardConfigurationFileName ) );
				if( File.Exists( EwlStatics.CombinePaths( installationConfigurationFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ) ) )
					IoMethods.CopyFile(
						EwlStatics.CombinePaths( installationConfigurationFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ),
						EwlStatics.CombinePaths( packageFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ) );
				if( File.Exists( installation.ExistingInstallationLogic.RuntimeConfiguration.InstallationSharedConfigurationFilePath ) )
					IoMethods.CopyFile(
						installation.ExistingInstallationLogic.RuntimeConfiguration.InstallationSharedConfigurationFilePath,
						EwlStatics.CombinePaths( packageFolderPath, InstallationConfiguration.InstallationSharedConfigurationFileName ) );
				if( installation.ExistingInstallationLogic.RuntimeConfiguration.SystemUsesLegacyEwl == true ) {
					var legacyInstallationConfigurationFolderPath = EwlStatics.CombinePaths(
						InstallationFileStatics.GetGeneralFilesFolderPath( installation.GeneralLogic.Path, true ),
						InstallationConfiguration.ConfigurationFolderName,
						InstallationConfiguration.InstallationConfigurationFolderName,
						InstallationConfiguration.InstallationsFolderName,
						Path.GetFileName( installationConfigurationFolderPath ) );
					var legacyPackageFolderPath = EwlStatics.CombinePaths( packageFolderPath, "Legacy" );
					IoMethods.CopyFile(
						EwlStatics.CombinePaths( legacyInstallationConfigurationFolderPath, InstallationConfiguration.InstallationStandardConfigurationFileName ),
						EwlStatics.CombinePaths( legacyPackageFolderPath, InstallationConfiguration.InstallationStandardConfigurationFileName ) );
					if( File.Exists(
						   EwlStatics.CombinePaths( legacyInstallationConfigurationFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ) ) )
						IoMethods.CopyFile(
							EwlStatics.CombinePaths( legacyInstallationConfigurationFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ),
							EwlStatics.CombinePaths( legacyPackageFolderPath, InstallationConfiguration.InstallationCustomConfigurationFileName ) );
				}
				buildMessageInstallation.ConfigurationPackage = ZipOps.ZipFolderAsByteArray( packageFolderPath );

				build.Installations.Add( buildMessageInstallation );
				operationResult.NumberOfBytesTransferred += buildMessageInstallation.ConfigurationPackage.LongLength;
			}

		build.NuGetPackages = [ ];
		if( installation.DevelopmentInstallationLogic.SystemIsEwl || installation.SystemIsTewl() )
			build.NuGetPackages.AddRange( packageEwl( installation, packagingConfiguration, logicPackagesFolderPath ) );

		if( installation is not RecognizedDevelopmentInstallation recognizedInstallation )
			return;

		build.SystemId = recognizedInstallation.KnownSystemLogic.RsisSystem.Id;

		operationResult.TimeSpentWaitingForNetwork = EwlStatics.ExecuteTimedRegion( () => SystemManagerConnectionStatics.ExecuteActionWithSystemManagerClient(
			"build upload",
			client => Task.Run( async () => {
					using var content = HttpClientTools.GetRequestContentFromWriter( stream => XmlOps.SerializeIntoStream( build, stream ) );
					using var response = await client.PostAsync( SystemManagerConnectionStatics.BuildsUrlSegment, content );
					response.EnsureSuccessStatusCode();
				} )
				.Wait(),
			supportLargePayload: true ) );
	}

	private void packageWebApps( DevelopmentInstallation installation, string serverSideLogicFolderPath ) {
		foreach( var app in installation.ExistingInstallationLogic.RuntimeConfiguration.WebApplications ) {
			var project = installation.DevelopmentInstallationLogic.DevelopmentConfiguration.GetWebProject( app.Name );
			if( AppStatics.WebProjectIsLegacy( installation, app ) ) {
				IoMethods.ExecuteWithTempFolder( folderPath => {
					var publishProfilePath = EwlStatics.CombinePaths( folderPath, "Publish.pubxml" );

					var packagesConfigFilePath = EwlStatics.CombinePaths( app.Path, "packages.config" );
					var isSitefinity = File.Exists( packagesConfigFilePath ) && XElement.Load( packagesConfigFilePath )
						                   .Elements( "package" )
						                   .Any( i => string.Equals( (string?)i.Attribute( "id" ), "Telerik.Sitefinity.Core", StringComparison.OrdinalIgnoreCase ) );
					File.WriteAllText(
						publishProfilePath,
						$"""
						 <?xml version="1.0" encoding="utf-8"?>
						 <Project ToolsVersion="4.0" xmlns="http://schemas.microsoft.com/developer/msbuild/2003">
						   <PropertyGroup>
						     <WebPublishMethod>FileSystem</WebPublishMethod>
						     <PublishProvider>FileSystem</PublishProvider>
						     <LastUsedBuildConfiguration>Release</LastUsedBuildConfiguration>
						     <LastUsedPlatform>Any CPU</LastUsedPlatform>
						     <SiteUrlToLaunchAfterPublish />
						     <LaunchSiteAfterPublish>False</LaunchSiteAfterPublish>
						     <ExcludeApp_Data>False</ExcludeApp_Data>
						     <DeleteExistingFiles>True</DeleteExistingFiles>
						     <PrecompileBeforePublish>{!isSitefinity}</PrecompileBeforePublish>
						     <EnableUpdateable>False</EnableUpdateable>
						     <DebugSymbols>True</DebugSymbols>
						     <WDPMergeOption>MergeAllOutputsToASingleAssembly</WDPMergeOption>
						     <UseMerge>True</UseMerge>
						     <SingleAssemblyName>{project.NamespaceAndAssemblyName}.Package</SingleAssemblyName>
						   </PropertyGroup>
						   <Target Name="EwlSetMergeAssemblyInfo" AfterTargets="AspNetPreCompile">
						     <PropertyGroup>
						       <AssemblyInfoDll>$(TargetPath)</AssemblyInfoDll>
						     </PropertyGroup>
						   </Target>
						 </Project>
						 """ );

					TewlContrib.ProcessTools.RunProgram(
						EwlStatics.CombinePaths(
							TewlContrib.ProcessTools.RunProgram(
									EwlStatics.CombinePaths( Environment.GetEnvironmentVariable( "ProgramFiles(x86)" )!, "Microsoft Visual Studio/Installer/vswhere" ),
									"-latest -property installationPath",
									"",
									true )
								.TrimEnd(),
							"MSBuild/Current/Bin/MSBuild.exe" /* need .exe because there’s a folder with the same name */ ),
						StringTools.ConcatenateWithDelimiter(
							" ",
							$"\"{EwlStatics.CombinePaths( installation.GeneralLogic.Path, app.Name, app.Name + ".csproj" )}\"",
							"-property:Configuration=Release",
							$"-property:PublishProfile=\"{publishProfilePath}\"",
							"-property:DeployOnBuild=true",
							$"-property:AspnetMergePath=\"{AppStatics.GetDotNetToolsFolderPath()}\"",
							$"-property:publishurl=\"{EwlStatics.CombinePaths( serverSideLogicFolderPath, "Legacy", app.Name )}\"",
							"-property:MvcBuildViews=false",
							"-verbosity:minimal" ),
						"",
						true );
				} );

				var webConfigPath = EwlStatics.CombinePaths( serverSideLogicFolderPath, "Legacy", app.Name, WebApplication.WebConfigFileName );
				var webConfig = XDocument.Load( webConfigPath, LoadOptions.PreserveWhitespace );
				if( webConfig.Root!.ToCollection()
					    .Concat( webConfig.Root!.Elements( "location" ).Where( i => (string?)i.Attribute( "path" ) == "." ) )
					    .Elements( "system.web" )
					    .Elements( "compilation" )
					    .FirstOrDefault() is {} compilation )
					compilation.SetAttributeValue( "debug", "false" );
				if( webConfig.Root.Element( "system.webServer" )
					    ?.Element( "modules" )
					    ?.Nodes()
					    .OfType<XComment>()
					    .SingleOrDefault( i => i.Value.Trim().Equals( """<add name="HttpCacheModule" />""", StringComparison.Ordinal ) ) is {} cacheModuleComment )
					cacheModuleComment.ReplaceWith( new XElement( "add", new XAttribute( "name", "HttpCacheModule" ) ) );
				webConfig.Save( webConfigPath, SaveOptions.DisableFormatting );

				continue;
			}

			publishApp( EwlStatics.CombinePaths( installation.GeneralLogic.Path, app.Name ), EwlStatics.CombinePaths( serverSideLogicFolderPath, app.Name ) );
			IoMethods.CopyFolder(
				EwlStatics.CombinePaths( installation.GeneralLogic.Path, app.Name, StaticFile.AppStaticFilesFolderName ),
				EwlStatics.CombinePaths( serverSideLogicFolderPath, app.Name, StaticFile.AppStaticFilesFolderName ),
				false );
			IoMethods.DeleteFolder(
				EwlStatics.CombinePaths( serverSideLogicFolderPath, app.Name, StaticFile.AppStaticFilesFolderName, AppStatics.StaticFileLogicFolderName ) );
			File.WriteAllText(
				EwlStatics.CombinePaths( serverSideLogicFolderPath, app.Name, WebApplication.WebConfigFileName ),
				File.ReadAllText( EwlStatics.CombinePaths( ConfigurationStatics.FilesFolderPath, "Web Project Configuration", WebApplication.WebConfigFileName ) )
					.Replace( "@@AssemblyPath", @".\{0}.exe".FormatWith( project.NamespaceAndAssemblyName ) )
					.Replace( "@@InitializationTimeoutSeconds", DurationPattern.CreateWithInvariantCulture( "%S" ).Format( EwfOps.InitializationTimeout ) ),
				Encoding.UTF8 );
		}

		var frameworkStaticFilesFolderPath = StaticFile.GetFrameworkStaticFilesFolderPath( installation.ExistingInstallationLogic.RuntimeConfiguration );
		if( installation.DevelopmentInstallationLogic.SystemIsEwl || Directory.Exists( frameworkStaticFilesFolderPath ) ) {
			IoMethods.CopyFolder(
				frameworkStaticFilesFolderPath,
				EwlStatics.CombinePaths( serverSideLogicFolderPath, InstallationFileStatics.WebFrameworkStaticFilesFolderName ),
				false );
			if( installation.DevelopmentInstallationLogic.SystemIsEwl )
				IoMethods.DeleteFolder(
					EwlStatics.CombinePaths(
						serverSideLogicFolderPath,
						InstallationFileStatics.WebFrameworkStaticFilesFolderName,
						AppStatics.StaticFileLogicFolderName ) );
		}
	}

	private void packageBackgroundServices( DevelopmentInstallation installation, string serverSideLogicFolderPath ) {
		foreach( var service in installation.ExistingInstallationLogic.RuntimeConfiguration.BackgroundServices )
			publishApp( EwlStatics.CombinePaths( installation.GeneralLogic.Path, service.Name ), EwlStatics.CombinePaths( serverSideLogicFolderPath, service.Name ) );
	}

	private void packageServerSideConsoleApps( DevelopmentInstallation installation, string serverSideLogicFolderPath ) {
		foreach( var project in installation.DevelopmentInstallationLogic.DevelopmentConfiguration.ServerSideConsoleProjectsNonNullable )
			copyServerSideProject( installation, serverSideLogicFolderPath, project.Name );

		// Always copy special projects.
		var testRunnerFolder = EwlStatics.CombinePaths( installation.GeneralLogic.Path, IsuStatics.TestRunnerProjectName );
		if( Directory.Exists( testRunnerFolder ) )
			copyServerSideProject( installation, serverSideLogicFolderPath, IsuStatics.TestRunnerProjectName );

		if( installation.SystemIsTewl() )
			return;

		if( File.Exists(
			   EwlStatics.CombinePaths( installation.GeneralLogic.Path, IsuStatics.DataMigratorProjectName, $"{IsuStatics.DataMigratorProjectName}.csproj" ) ) )
			copyServerSideProject( installation, serverSideLogicFolderPath, IsuStatics.DataMigratorProjectName );

		TewlContrib.ProcessTools.RunProgram(
			"dotnet",
			$"""
			 restore "{EwlStatics.CombinePaths( installation.GeneralLogic.Path, IsuStatics.DataCleanerProjectName )}"
			 """,
			"",
			true );
		copyServerSideProject( installation, serverSideLogicFolderPath, IsuStatics.DataCleanerProjectName );

		if( File.Exists(
			   EwlStatics.CombinePaths(
				   installation.GeneralLogic.Path,
				   AppStatics.AzureJobDispatcherProjectName,
				   $"{AppStatics.AzureJobDispatcherProjectName}.csproj" ) ) ) {
			TewlContrib.ProcessTools.RunProgram(
				"dotnet",
				$"""
				 restore "{EwlStatics.CombinePaths( installation.GeneralLogic.Path, AppStatics.AzureJobDispatcherProjectName )}"
				 """,
				"",
				true );
			copyServerSideProject( installation, serverSideLogicFolderPath, AppStatics.AzureJobDispatcherProjectName );
		}
	}

	private void copyServerSideProject( DevelopmentInstallation installation, string serverSideLogicFolderPath, string project ) {
		publishApp( EwlStatics.CombinePaths( installation.GeneralLogic.Path, project ), EwlStatics.CombinePaths( serverSideLogicFolderPath, project ) );
	}

	private void packageLegacyGeneralFiles( DevelopmentInstallation installation, string folderPath ) {
		IoMethods.CopyFile(
			EwlStatics.CombinePaths(
				InstallationFileStatics.GetGeneralFilesFolderPath( installation.GeneralLogic.Path, true ),
				InstallationConfiguration.ConfigurationFolderName,
				InstallationConfiguration.SystemGeneralConfigurationFileName ),
			EwlStatics.CombinePaths( folderPath, InstallationConfiguration.ConfigurationFolderName, InstallationConfiguration.SystemGeneralConfigurationFileName ) );
		var filesFolderSourcePath = EwlStatics.CombinePaths(
			InstallationFileStatics.GetGeneralFilesFolderPath( installation.GeneralLogic.Path, true ),
			InstallationFileStatics.FilesFolderName );
		if( Directory.Exists( filesFolderSourcePath ) )
			IoMethods.CopyFolder( filesFolderSourcePath, EwlStatics.CombinePaths( folderPath, InstallationFileStatics.FilesFolderName ), false );
	}

	private void packageClientSideApp( DevelopmentInstallation installation, string clientSideAppFolder ) {
		var projectName = installation.DevelopmentInstallationLogic.DevelopmentConfiguration.clientSideAppProject.Name;
		publishApp( EwlStatics.CombinePaths( installation.GeneralLogic.Path, projectName ), EwlStatics.CombinePaths( clientSideAppFolder, projectName ) );

		if( installation.SystemIsSystemManager() )
			TewlContrib.ProcessTools.RunProgram(
				"dotnet",
				$"""
				 publish "{EwlStatics.CombinePaths( installation.GeneralLogic.Path, projectName )}" --configuration Release --output "{EwlStatics.CombinePaths( clientSideAppFolder, projectName.ToUrlSlug() )}" --runtime linux-x64 --no-self-contained
				 """,
				"",
				true );
	}

	private IEnumerable<InstallationSupportUtility.SystemManagerInterface.Messages.BuildMessage.NuGetPackage> packageEwl(
		DevelopmentInstallation installation, PackagingConfiguration packagingConfiguration, string logicPackagesFolderPath ) =>
		CreateEwlNuGetPackages( installation, packagingConfiguration, false, logicPackagesFolderPath, [ true, false ] )
			.Select( i => {
				var package = new InstallationSupportUtility.SystemManagerInterface.Messages.BuildMessage.NuGetPackage();
				package.Id = i.id;
				package.Prerelease = i.packages[ 0 ];
				package.Stable = i.packages[ 1 ];
				return package;
			} );
}