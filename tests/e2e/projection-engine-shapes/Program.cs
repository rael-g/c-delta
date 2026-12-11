using System.Runtime.CompilerServices;
using Sh;

[Import("shapes.h", IncludeDirs = ["."], Only = ["sh_", "SH_"], Project = "Sh")]
static unsafe partial class Raw { }

static unsafe class Program
{
    static int Main()
    {
        if (Api.Scale(10) != 5 || Api.Scale(10, 2.0f) != 20)
        {
            return 1;
        }

        Raw.sh_box box = default;
        box.w = 6;
        box.h = 7;
        if (Api.Area(in box) != 42)
        {
            return 2;
        }

        Result<Raw.sh_box, StatusError> made = Api.Make();
        if (made.IsError || made.Value.w * made.Value.h != 12)
        {
            return 3;
        }

        Api.Open(out Raw.sh_stream stream);
        if (stream.Step(5) != 15 || stream.position.Value != 15)
        {
            return 4;
        }

        int seen = 0;
        Api.Each((in Raw.sh_box item, ref Raw.sh_stream sink) =>
        {
            seen = item.w * item.h + sink.Step(1);
        });
        if (seen != 21)
        {
            return 5;
        }

        Result<INode, StatusError> child = Api.Root().Child();
        if (child.IsError || child.Value.Value() != 9)
        {
            return 7;
        }

        int poked = 41;
        Api.Poke(1, in poked);
        ref int cell = ref Api.Cell<int>(1);
        if (cell != 41 || !Unsafe.IsNullRef(ref Api.Cell<int>(9)))
        {
            return 9;
        }

        cell = 43;
        if (Api.Cell<int>(1) != 43)
        {
            return 10;
        }

        stream.Data<int>(2) = 5;
        if (stream.Data<int>(2) != 5)
        {
            return 11;
        }

        string said = "";
        Api.Say(message => said = message);
        if (said != "hello")
        {
            return 8;
        }

        ReadOnlySpan<Raw.sh_box> boxes = Raw.sh_boxes;
        return boxes.Length == 2 && boxes[1].h == 4 ? 0 : 6;
    }
}
