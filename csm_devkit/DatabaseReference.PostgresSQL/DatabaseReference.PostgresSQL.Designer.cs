using CSharp_Database_Extension.Abstractions.Bases;
using CSharp_Database_Extension.Common.Enums;
using CSharp_Database_Extension.Common.Models;
using CSharp_Database_Extension.Common.Utils;

using CSharp_Extension.Common.Utils;
using CSharp_Extension.Common.Utils.Abstractions.Interfaces;

namespace DatabaseReference.PostgresSQL;

/// Auto-Generated file by CSM DevKit auto migrations generation per provider (12/14/2026 4:32:20 AM)[UTC]. 

public sealed class DatabaseReference_PostgresSQL_Designer
    : DatabaseDesignerBase<DatabaseReferenceContext> {

    public DatabaseReference_PostgresSQL_Designer() 
        : base(
                new ConsoleUtils()
            ) {
    }

    override public DatabaseReferenceContext CreateDatabase(string[] args) {
        /// Please replace signature after migration file is generated.
        DatabaseOptions<DatabaseReferenceContext> options = new() {
            Provider = DatabaseProviders.PostgresSQL,
            Migrations = GetType().Assembly,
            Signature = ""
        };

        ISystemUtils systemUtils = new SystemUtils();
        return new DatabaseReferenceContext(
                options,
                new DatabaseDeps {
                    SystemUtils = systemUtils,
                    ConsoleUtils = _consoleUtils,
                    DatabaseUtils = new DatabaseUtils(systemUtils),
                }
            );
    }
}