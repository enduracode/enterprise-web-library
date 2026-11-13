using System.ComponentModel;
using System.Reflection;
using Dapper;
using EnterpriseWebLibrary.Configuration;
using EnterpriseWebLibrary.DataAccess;
using EnterpriseWebLibrary.DatabaseSpecification;
using EnterpriseWebLibrary.DatabaseSpecification.Databases;
using EnterpriseWebLibrary.ExternalFunctionality;
using FluentMigrator.Expressions;
using FluentMigrator.Runner;
using FluentMigrator.Runner.Conventions;
using FluentMigrator.Runner.VersionTableInfo;
using JetBrains.Annotations;
using Microsoft.Extensions.DependencyInjection;
using NodaTime;

namespace EnterpriseWebLibrary;

/// <summary>
/// Generated code use only.
/// </summary>
[ PublicAPI ]
[ EditorBrowsable( EditorBrowsableState.Never ) ]
public static class DataMigrationOps {
	private static readonly Duration commandTimeout = Duration.FromMinutes( 60 );

	private sealed class ConventionSet: DefaultConventionSet, IColumnsConvention, IConstraintConvention, IForeignKeyConvention, IIndexConvention {
		private readonly bool namesUseSnakeCase;

		public ConventionSet( bool namesUseSnakeCase ) {
			this.namesUseSnakeCase = namesUseSnakeCase;

			ColumnsConventions[ 0 ] = this;
			ConstraintConventions[ 0 ] = this;
			ForeignKeyConventions[ 0 ] = this;
			IndexConventions[ 0 ] = this;
		}

		IColumnsExpression IColumnsConvention.Apply( IColumnsExpression expression ) {
			foreach( var column in expression.Columns )
				if( column.IsPrimaryKey && string.IsNullOrEmpty( column.PrimaryKeyName ) )
					column.PrimaryKeyName = getName( [ string.IsNullOrEmpty( column.TableName ) ? expression.TableName : column.TableName, "Pk" ] );
			return expression;
		}

		IConstraintExpression IConstraintConvention.Apply( IConstraintExpression expression ) {
			var constraint = expression.Constraint;
			if( string.IsNullOrEmpty( constraint.ConstraintName ) )
				constraint.ConstraintName = getName(
					constraint.IsPrimaryKeyConstraint ? [ constraint.TableName, "Pk" ] : [ constraint.TableName, .. constraint.Columns, "Unique" ] );
			return expression;
		}

		IForeignKeyExpression IForeignKeyConvention.Apply( IForeignKeyExpression expression ) {
			var foreignKey = expression.ForeignKey;
			if( string.IsNullOrEmpty( foreignKey.Name ) )
				foreignKey.Name = getName( [ foreignKey.ForeignTable, .. foreignKey.ForeignColumns, "Fk" ] );
			return expression;
		}

		IIndexExpression IIndexConvention.Apply( IIndexExpression expression ) {
			var index = expression.Index;
			if( string.IsNullOrEmpty( index.Name ) )
				index.Name = getName( [ index.TableName, .. index.Columns.Select( i => i.Name ), index.IsUnique ? "Unique" : "Index" ] );
			return expression;
		}

		private string getName( IEnumerable<string> components ) =>
			namesUseSnakeCase ? StringTools.ConcatenateWithDelimiter( "_", components ).ToLowerInvariant() : string.Concat( components );
	}

	private class TableConfiguration: IVersionTableMetaData {
		bool IVersionTableMetaData.OwnsSchema => true;
		string IVersionTableMetaData.SchemaName => "";
		public string TableName => GetMigrationTableName( ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo! );
		string IVersionTableMetaData.ColumnName => isPostgres ? "version" : isOracle ? "VERSION" : "Version";
		string IVersionTableMetaData.AppliedOnColumnName => isPostgres ? "applied_time" : isOracle ? "APPLIED_TIME" : "AppliedTime";
		string IVersionTableMetaData.DescriptionColumnName => isPostgres ? "description" : isOracle ? "DESCRIPTION" : "Description";
		string IVersionTableMetaData.UniqueIndexName => TableName + ( isPostgres ? "_version_index" : isOracle ? "_VERSION_INDEX" : "VersionIndex" );

		private bool isPostgres => ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo is PostgresInfo;
		private bool isOracle => ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo is OracleInfo;

		// As of April 2025, returning true causes exceptions because FluentMigrator tries to create both a PK and index with the same name.
		bool IVersionTableMetaData.CreateWithPrimaryKey => false;
	}

	/// <summary>
	/// Generated code use only.
	/// </summary>
	[ EditorBrowsable( EditorBrowsableState.Never ) ]
	public static int MigrateData( SystemExternalFunctionalityProvider? externalFunctionalityProvider ) {
		var initializationLog = "";
		ConfigurationStatics.Init( "", "Data Migrator", false, ref initializationLog );

		ExternalFunctionalityStatics.Init( new SpecifiedValue<SystemExternalFunctionalityProvider?>( externalFunctionalityProvider ) );
		PostgresInfo.Init( () => ExternalFunctionalityStatics.ExternalPostgresProvider );
		MySqlInfo.Init( () => ExternalFunctionalityStatics.ExternalMySqlProvider );
		OracleInfo.Init( () => ExternalFunctionalityStatics.ExternalOracleDatabaseProvider );
		SqliteInfo.Init( () => ExternalFunctionalityStatics.ExternalSqliteProvider );

		Console.WriteLine( $"{EwlStatics.EwlInitialism} {ConfigurationStatics.AppName} for {ConfigurationStatics.InstallationConfiguration.SystemName}" );

		var appAssembly = Assembly.GetCallingAssembly();
		using var serviceProvider = new ServiceCollection().AddFluentMigratorCore()
			.ConfigureRunner( builder => {
				var identityOverride = Environment.GetEnvironmentVariable( $"{EwlStatics.EwlInitialism.EnglishToPascal()}DataMigratorManagedIdentityName" ) is {} name
					                       ? new DatabaseClientIdentity(
						                       name,
						                       Environment.GetEnvironmentVariable( $"{EwlStatics.EwlInitialism.EnglishToPascal()}DataMigratorManagedIdentityClientId" )! )
					                       : null;
				builder.addDatabaseServices( ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo!, identityOverride )
					.WithGlobalConnectionString(
						ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo!.GetConnectionString( 60, identityOverride: identityOverride ) )
					.WithGlobalCommandTimeout( commandTimeout.ToTimeSpan() )
					.ScanIn( appAssembly )
					.For.Migrations();
			} )
			.AddScoped<IConventionSet>( _ => new ConventionSet( ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo is PostgresInfo or OracleInfo ) )
			.AddScoped( typeof( IVersionTableMetaData ), typeof( TableConfiguration ) )
			.AddLogging( builder => builder.AddFluentMigratorConsole() )
			.BuildServiceProvider();
		using var scope = serviceProvider.CreateScope();

		SqlMapper.Settings.CommandTimeout = (int)commandTimeout.TotalSeconds;

		var runner = scope.ServiceProvider.GetRequiredService<IMigrationRunner>();
		try {
			runner.MigrateUp();
		}
		catch( Exception e ) {
			var outer = DataAccessMethods.CreateDbConnectionException( ConfigurationStatics.InstallationConfiguration.PrimaryDatabaseInfo!, "migrating data in", e );
			Console.Error.WriteLine( outer.Message );
			Console.Error.WriteLine( e.ToString() );
			return 1;
		}

		return 0;
	}

	private static IMigrationRunnerBuilder addDatabaseServices(
		this IMigrationRunnerBuilder builder, DatabaseInfo databaseInfo, DatabaseClientIdentity? identityOverride ) {
		databaseInfo.RegisterDependencyInjectionServicesForMigration( builder, identityOverride );
		return builder;
	}

	/// <summary>
	/// Development Utility use only.
	/// </summary>
	public static string GetMigrationTableName( DatabaseInfo databaseInfo ) =>
		databaseInfo switch
			{
				PostgresInfo or MySqlInfo => "{0}_migrations".FormatWith( EwlStatics.EwlInitialism.ToLowerInvariant() ),
				OracleInfo => "{0}_MIGRATIONS".FormatWith( EwlStatics.EwlInitialism.ToUpperInvariant() ),
				_ => "{0}Migrations".FormatWith( EwlStatics.EwlInitialism.EnglishToPascal() )
			};
}