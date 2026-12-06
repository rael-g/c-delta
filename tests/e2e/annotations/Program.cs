[Import("sqlite3.h", Only = ["sqlite3_open", "sqlite3_close", "SQLITE_OK"])]
static unsafe partial class Sq { }

static unsafe class Program
{
    static int Main()
    {
        Sq.sqlite3* database = null;
        fixed (byte* memory = ":memory:".Bytes)
        {
            if (Sq.sqlite3_open(memory, &database) != Sq.SQLITE_OK)
            {
                return 1;
            }
        }

        return Sq.sqlite3_close(database);
    }
}
