namespace CDelta.Toolchain;

public sealed record ZigCaches(string Local, string Global)
{
    private const string LocalVariable = "ZIG_LOCAL_CACHE_DIR";
    private const string GlobalVariable = "ZIG_GLOBAL_CACHE_DIR";

    public IReadOnlyDictionary<string, string> Environment => new Dictionary<string, string>
    {
        [LocalVariable] = Local,
        [GlobalVariable] = Global,
    };

    public void EmptyLocal()
    {
        try
        {
            if (!Directory.Exists(Local))
            {
                return;
            }

            foreach (string entry in Directory.EnumerateFileSystemEntries(Local))
            {
                if (Directory.Exists(entry))
                {
                    Directory.Delete(entry, true);
                }
                else
                {
                    File.Delete(entry);
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }

    public void RemoveLocal()
    {
        EmptyLocal();
        try
        {
            if (Directory.Exists(Local))
            {
                Directory.Delete(Local);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
        }
    }
}
