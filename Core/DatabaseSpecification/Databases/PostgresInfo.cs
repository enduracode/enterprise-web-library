using System.Data.Common;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Azure.Core;
using Azure.Identity;
using EnterpriseWebLibrary.DataAccess;
using EnterpriseWebLibrary.ExternalFunctionality;
using EnterpriseWebLibrary.InstallationSupportUtility.DatabaseAbstraction;
using FluentMigrator.Runner;
using StackExchange.Profiling;
using StackExchange.Profiling.Data;

namespace EnterpriseWebLibrary.DatabaseSpecification.Databases;

/// <summary>
/// Contains information about a PostgreSQL database.
/// </summary>
public class PostgresInfo: DatabaseInfo {
	private const int maxIdentifierBytes = 63;
	private static Lazy<ExternalPostgresProvider>? provider;

	internal static void Init( Func<ExternalPostgresProvider> providerGetter ) {
		provider = new Lazy<ExternalPostgresProvider>( providerGetter );
	}

	internal static string GetValidRoleName( string name ) =>
		Encoding.UTF8.GetByteCount( name ) > maxIdentifierBytes ? throw new Exception( $"The role name must not exceed {maxIdentifierBytes} UTF-8 bytes." ) : name;

	/// <summary>
	/// Returns the owner role name for the specified database. This role is necessary so that both the data migrator and ISU can share ownership of database
	/// objects, mainly to be able to ALTER and DROP them.
	/// </summary>
	internal static string GetOwnerRoleName( string database ) {
		const string suffix = "_owner";
		var maxBytes = maxIdentifierBytes - Encoding.UTF8.GetByteCount( suffix );
		if( Encoding.UTF8.GetByteCount( database ) > maxBytes )
			throw new Exception( $"The database name must not exceed {maxBytes} UTF-8 bytes." );
		return database + suffix;
	}

	private readonly string secondaryDatabaseName;
	public string Host { get; }
	public ushort? Port { get; }
	public string Database { get; }
	private readonly bool supportsConnectionPooling;

	/// <summary>
	/// Creates a new PostgreSQL information object. Specify the empty string for the secondary database name if this represents the primary database. Pass the
	/// empty string for the host to represent the local machine.
	/// </summary>
	public PostgresInfo( string secondaryDatabaseName, string host, ushort? port, string database, bool supportsConnectionPooling ) {
		this.secondaryDatabaseName = secondaryDatabaseName;
		Host = host;
		Port = port is 0 ? throw new ArgumentOutOfRangeException( nameof(port) ) : port;
		Database = database;
		this.supportsConnectionPooling = supportsConnectionPooling;
	}

	string DatabaseInfo.SecondaryDatabaseName => secondaryDatabaseName;

	string DatabaseInfo.GetDelimitedIdentifier( string databaseObject ) =>
		$"""
		 "{databaseObject.Replace( "\"", "\"\"", StringComparison.Ordinal )}"
		 """;

	string DatabaseInfo.ParameterPrefix => "@";
	string DatabaseInfo.LastAutoIncrementValueExpression => "";

	// Postgres doesn’t have a query cache.
	string DatabaseInfo.QueryCacheHint => "";

	/// <summary>
	/// Gets the username, or the empty string if not a managed identity.
	/// </summary>
	public string GetUser() =>
		Environment.GetEnvironmentVariable( $"{EwlStatics.EwlInitialism.EnglishToPascal()}EntraAdminGroupName" ) is {} admin
			? GetValidRoleName( admin )
			: Environment.GetEnvironmentVariable( "WEBSITE_SITE_NAME" ) is {} appServiceName /* Azure App Service */
				? GetValidRoleName( appServiceName )
				: Environment.GetEnvironmentVariable( "CONTAINER_APP_JOB_NAME" ) is {} containerAppJobName /* Azure Container Apps job */
					? GetValidRoleName( containerAppJobName )
					: "";

	internal string GetPassword() => getManagedIdentityToken( new ManagedIdentityCredential( ManagedIdentityId.SystemAssigned ) );

	string DatabaseInfo.GetConnectionString( int timeout, DatabaseClientIdentity? identityOverride ) =>
		provider!.Value.GetConnectionString(
			Host,
			Port,
			identityOverride is null ? GetUser() : GetValidRoleName( identityOverride.Name ),
			Database,
			supportsConnectionPooling,
			timeout );

	DbConnection DatabaseInfo.CreateConnection( string connectionString ) => provider!.Value.CreateConnection( connectionString, getPasswordGetters( null ) );

	DbCommand DatabaseInfo.CreateCommand() => new ProfiledDbCommand( provider!.Value.CreateCommand(), null, MiniProfiler.Current );

	DbParameter DatabaseInfo.CreateParameter() => provider!.Value.CreateParameter();

	void DatabaseInfo.SetParameterType( DbParameter parameter, string dbTypeString ) => provider!.Value.SetParameterType( parameter, dbTypeString );

	string DatabaseInfo.GetDbTypeString( object databaseSpecificType ) => provider!.Value.GetDbTypeString( databaseSpecificType );

	public IReadOnlyCollection<InferredParameter> InferStatementParameterTypes( DatabaseConnection connection, string statement ) =>
		provider!.Value.InferStatementParameterTypes( connection, statement );

	void DatabaseInfo.RegisterDependencyInjectionServicesForMigration( IMigrationRunnerBuilder builder, DatabaseClientIdentity? identityOverride ) =>
		provider!.Value.RegisterDependencyInjectionServicesForMigration( builder, getPasswordGetters( identityOverride ) );

	private ( Func<string> sync, Func<CancellationToken, ValueTask<string>> async )? getPasswordGetters( DatabaseClientIdentity? identityOverride ) {
		var credential = identityOverride is not null ? new ManagedIdentityCredential( ManagedIdentityId.FromUserAssignedClientId( identityOverride.ClientId ) ) :
		                 GetUser().Length > 0 ? new ManagedIdentityCredential( ManagedIdentityId.SystemAssigned ) : null;
		return credential is null
			       ? null
			       : ( () => getManagedIdentityToken( credential ),
				         async cancellationToken => ( await credential.GetTokenAsync( getTokenRequestContext(), cancellationToken ) ).Token );
	}

	private string getManagedIdentityToken( ManagedIdentityCredential credential ) => credential.GetToken( getTokenRequestContext() ).Token;

	private TokenRequestContext getTokenRequestContext() => new( [ "https://ossrdbms-aad.database.windows.net/.default" ] );
}