using System.Data.Common;
using FluentMigrator.Runner;

namespace EnterpriseWebLibrary.DatabaseSpecification;

/// <summary>
/// Contains information about a database.
/// </summary>
public interface DatabaseInfo {
	/// <summary>
	/// If this is a secondary database, gets the name. Returns the empty string if this is the primary database.
	/// </summary>
	string SecondaryDatabaseName { get; }

	/// <summary>
	/// Returns a delimited identifier representing the specified database object.
	/// </summary>
	string GetDelimitedIdentifier( string databaseObject );

	/// <summary>
	/// Returns the prefix used for parameters in SQL queries (@, :, etc.).
	/// </summary>
	string ParameterPrefix { get; }

	/// <summary>
	/// Returns the empty string if the database does not support auto-increment columns.
	/// </summary>
	string LastAutoIncrementValueExpression { get; }

	/// <summary>
	/// Returns the hint used in SELECT statements to instruct the database to cache the results.
	/// </summary>
	string QueryCacheHint { get; }

	/// <summary>
	/// Returns the connection string for the database.
	/// </summary>
	string GetConnectionString( int timeout, DatabaseClientIdentity? identityOverride = null );

	/// <summary>
	/// Creates an ADO.NET database connection to the database.
	/// </summary>
	DbConnection CreateConnection( string connectionString );

	/// <summary>
	/// Creates an ADO.NET command for the database.
	/// </summary>
	DbCommand CreateCommand();

	/// <summary>
	/// Creates an ADO.NET command parameter for the database.
	/// </summary>
	DbParameter CreateParameter();

	/// <summary>
	/// Sets the specified parameter’s database-specific type to the type represented by the specified string.
	/// </summary>
	void SetParameterType( DbParameter parameter, string dbTypeString );

	/// <summary>
	/// Gets the string that represents the specified database-specific type.
	/// </summary>
	string GetDbTypeString( object databaseSpecificType );

	/// <summary>
	/// Registers the dependency-injection services needed by the database for data migration.
	/// </summary>
	void RegisterDependencyInjectionServicesForMigration( IMigrationRunnerBuilder builder, DatabaseClientIdentity? identityOverride );
}