using Std;
using Sqlite;

[Import("sqlite3.h", Only = ["sqlite3_open", "sqlite3_close", "sqlite3_exec", "sqlite3_errmsg", "sqlite3_prepare_v2", "sqlite3_step", "sqlite3_finalize", "sqlite3_column_int", "sqlite3_column_text", "sqlite3_libversion", "SQLITE_OK", "SQLITE_ERROR", "SQLITE_INTERNAL", "SQLITE_PERM", "SQLITE_ABORT", "SQLITE_BUSY", "SQLITE_LOCKED", "SQLITE_NOMEM", "SQLITE_READONLY", "SQLITE_INTERRUPT", "SQLITE_IOERR", "SQLITE_CORRUPT", "SQLITE_NOTFOUND", "SQLITE_FULL", "SQLITE_CANTOPEN", "SQLITE_PROTOCOL", "SQLITE_EMPTY", "SQLITE_SCHEMA", "SQLITE_TOOBIG", "SQLITE_CONSTRAINT", "SQLITE_MISMATCH", "SQLITE_MISUSE", "SQLITE_NOLFS", "SQLITE_AUTH", "SQLITE_FORMAT", "SQLITE_RANGE", "SQLITE_NOTADB", "SQLITE_ROW", "SQLITE_DONE"], Project = "Sqlite")]
public static unsafe partial class Raw { }

static unsafe class Program
{
    private const int Success = 42;

    public static int Rows;
    public static int Columns;

    static bool Count(Span<CString> values, Span<CString> names)
    {
        Rows++;
        Columns = values.Length + names.Length;
        return true;
    }

    static int Main()
    {
        Result<Database, SqliteStatusError> opened = Api.Open(":memory:");
        if (opened.IsError)
        {
            return 1;
        }

        Database database = opened.Value;
        if (database.Exec("CREATE TABLE numbers (value INTEGER)", Count).IsError)
        {
            return 2;
        }

        if (database.Exec("INSERT INTO numbers VALUES (10), (20), (12)", Count).IsError)
        {
            return 3;
        }

        if (database.Exec("SELECT value FROM numbers", Count).IsError || Rows != 3 || Columns != 2)
        {
            return 6;
        }

        Result<Void, SqliteStatusError> rejected = database.Exec("NOT VALID SQL", Count);
        if (!rejected.IsError || rejected.Error != SqliteStatusError.Error)
        {
            return 8;
        }

        Statement statement = default;
        fixed (byte* query = "SELECT value FROM numbers".Bytes)
        {
            if (Raw.sqlite3_prepare_v2(database.Handle, query, -1, &statement.Handle, null) != 0)
            {
                return 4;
            }
        }

        int total = 0;
        while (true)
        {
            Result<SqliteStatus, SqliteStatusError> step = statement.Step();
            if (step.IsError)
            {
                return 7;
            }

            if (step.Value != SqliteStatus.Row)
            {
                break;
            }

            total += statement.ColumnInt(0);
        }

        statement.Dispose();
        database.Dispose();
        return Api.Libversion().Bytes.Length > 0 ? total : 5;
    }
}
