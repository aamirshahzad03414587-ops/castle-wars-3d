using Microsoft.EntityFrameworkCore;

namespace CastleWars.Server.Infrastructure;

public static class LedgerGuard
{
    public const string Sql = """
        CREATE OR REPLACE FUNCTION castlewars_forbid_ledger_mutation() RETURNS trigger AS $$
        BEGIN
          RAISE EXCEPTION 'ledger entries are append-only';
        END;
        $$ LANGUAGE plpgsql;

        DROP TRIGGER IF EXISTS ledger_no_mutation ON ledger_entries;
        CREATE TRIGGER ledger_no_mutation
        BEFORE UPDATE OR DELETE ON ledger_entries
        FOR EACH ROW EXECUTE FUNCTION castlewars_forbid_ledger_mutation();
        """;

    public static Task EnsureAsync(CastleWarsDb db, CancellationToken cancellationToken) =>
        db.Database.ExecuteSqlRawAsync(Sql, cancellationToken);
}
