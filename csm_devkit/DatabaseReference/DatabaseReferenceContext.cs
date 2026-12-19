using CSharp_Database_Extension;
using CSharp_Database_Extension.Common.Models;

namespace DatabaseReference;

public class DatabaseReferenceContext : DatabaseBase<DatabaseReferenceContext> {

    public DatabaseReferenceContext(
            DatabaseOptions<DatabaseReferenceContext> databaseOptions,
            DatabaseDeps dbDependencies
        )
        : base(databaseOptions, dbDependencies) {
    }
}
