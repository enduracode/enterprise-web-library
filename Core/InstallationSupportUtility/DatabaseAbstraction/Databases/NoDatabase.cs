using System.Data;
using EnterpriseWebLibrary.DataAccess;
using EnterpriseWebLibrary.DatabaseSpecification;

namespace EnterpriseWebLibrary.InstallationSupportUtility.DatabaseAbstraction.Databases;

class NoDatabase: Database {
	DatabaseInfo? Database.Info => null;

	string Database.SecondaryDatabaseName => throw new NotSupportedException();

	void Database.ExecuteSqlScriptInTransaction( string script ) {
		throw new NotSupportedException();
	}

	int Database.GetLineMarker() {
		throw new NotSupportedException();
	}

	void Database.UpdateLineMarker( int value ) {
		throw new NotSupportedException();
	}

	void Database.ExportToFile( ExportFile file ) {}

	void Database.DeleteAndReCreateFromFile(
		bool isLive, ExportFile file, IReadOnlyCollection<string> dataMigrationUsers, IReadOnlyCollection<string> dataModificationUsers ) {}

	IEnumerable<DataRow> Database.GetDataTypes() => throw new NotSupportedException();
	IEnumerable<DatabaseTable> Database.GetTables() => [ ];
	IEnumerable<string> Database.GetProcedures() => throw new NotSupportedException();
	IEnumerable<DataRow> Database.GetProcedureParameters( string procedure ) => throw new NotSupportedException();
	void Database.PerformMaintenance() {}
	void Database.ShrinkAfterPostUpdateDataCommands( bool databaseInAzure ) {}

	void Database.ExecuteDbMethod( Action<DatabaseConnection> method ) {
		throw new NotSupportedException();
	}
}