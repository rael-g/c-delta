using Sqlite;

[Import("sqlite3.h", Only = ["sqlite3_open", "sqlite3_close", "sqlite3_exec", "sqlite3_errmsg", "sqlite3_prepare_v2", "sqlite3_step", "sqlite3_finalize", "sqlite3_column_int", "sqlite3_column_text", "sqlite3_libversion", "SQLITE_OK", "SQLITE_ROW", "SQLITE_DONE"], Project = "Sqlite")]
public static unsafe partial class Raw { }

static unsafe class Program
{
    private const int Success = 42;

    static int Run(Database database, string sql)
    {
        fixed (byte* text = sql.Bytes)
        {
            return Raw.sqlite3_exec(database.Handle, text, null, null, null);
        }
    }

    static int Main()
    {
        if (Api.Open(":memory:", out Database database) != Api.Ok)
        {
            return 1;
        }

        if (Run(database, "CREATE TABLE numbers (value INTEGER)") != Api.Ok)
        {
            return 2;
        }

        if (Run(database, "INSERT INTO numbers VALUES (10), (20), (12)") != Api.Ok)
        {
            return 3;
        }

        Statement statement = default;
        fixed (byte* query = "SELECT value FROM numbers".Bytes)
        {
            if (Raw.sqlite3_prepare_v2(database.Handle, query, -1, &statement.Handle, null) != Api.Ok)
            {
                return 4;
            }
        }

        int total = 0;
        while (statement.Step() == Api.Row)
        {
            total += statement.ColumnInt(0);
        }

        statement.Dispose();
        database.Dispose();
        return Api.Libversion().Bytes.Length > 0 ? total : 5;
    }
}
