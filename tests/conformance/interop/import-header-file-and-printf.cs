[Import("stdio.h")]
static unsafe partial class C { }

static unsafe class Program
{
    static int Main()
    {
        var file = C.tmpfile();
        if (file == null) return 1;
        Defer(() => C.fclose(file));
        C.fputs("0123456789", file);
        C.rewind(file);

        int count = 0;
        int ch;
        while ((ch = C.fgetc(file)) != C.EOF)
        {
            count++;
            if (count > 3) break;
        }

        C.printf("read %d bytes\n", __arglist(count));
        return C.ferror(file) == 0 ? 0 : 2;
    }
}
