using System;
using Sqlite;

static unsafe class Program
{
    private const int Success = 42;

    static int Main()
    {
        int rows = 0;
        string last = "";
        ExecCallback count = (values, names) =>
        {
            rows++;
            last = names[0] + "=" + values[0];
            return true;
        };

        using Database database = Api.Open(":memory:");
        database.Exec("CREATE TABLE numbers (value INTEGER)", count);
        database.Exec("INSERT INTO numbers VALUES (10), (20), (12)", count);
        database.Exec("SELECT value FROM numbers", count);
        if (rows != 3 || last != "value=12")
        {
            return 1;
        }

        try
        {
            database.Exec("NOT VALID SQL", count);
            return 2;
        }
        catch (SqliteStatusException exception) when (exception.Error == SqliteStatusError.Error)
        {
        }

        if (!database.Errmsg().Contains("syntax error", StringComparison.Ordinal))
        {
            return 3;
        }

        try
        {
            database.Exec("SELECT value FROM numbers", (_, _) => throw new InvalidOperationException());
            return 4;
        }
        catch (InvalidOperationException)
        {
        }

        Statement statement = default;
        fixed (byte* query = "SELECT value FROM numbers"u8)
        {
            if (Raw.sqlite3_prepare_v2(database.Handle, query, -1, &statement.Handle, null) != 0)
            {
                return 5;
            }
        }

        int total = 0;
        while (statement.Step() == SqliteStatus.Row)
        {
            total += statement.ColumnInt(0);
        }

        statement.Close();
        return Api.Libversion().StartsWith('3') && total == Success ? Success : 6;
    }
}
