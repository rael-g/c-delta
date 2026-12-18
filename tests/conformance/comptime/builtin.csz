static class Program
{
    public static bool OnLinux = Builtin.Os == Os.Linux;

    static int Mode()
    {
        if (Builtin.Mode == BuildMode.Debug || Builtin.Mode == BuildMode.ReleaseSafe)
            return Builtin.SafetyChecks ? 1 : 100;
        return Builtin.SafetyChecks ? 100 : 1;
    }

    static int Main()
    {
        if (Builtin.Arch != Arch.X86_64)
            CompileError("this case runs on x86_64");
        int linux = OnLinux ? 10 : 0;
        int little = Builtin.Endian == Endian.Little && Builtin.Abi == Abi.Gnu ? 2 : 0;
        int libc = Builtin.LinkLibC && !Builtin.IsTest ? 4 : 0;
        return Mode() + linux + little + libc + Builtin.PointerSize;
    }
}
