using System.Runtime.CompilerServices;
using Sh;

[Import("shapes.h", IncludeDirs = ["."], Only = ["sh_", "SH_"], Project = "Sh")]
static unsafe partial class Raw { }

struct Ticker : IDesc
{
    public int Total;
    public int Finished;

    public int Update(ref Ctx ctx, int dt)
    {
        ctx.Tick += dt;
        Total += dt;
        return Total;
    }

    public void Finish() => Finished++;
}

static unsafe class Program
{
    static int Main()
    {
        if (Api.Scale(10) != 5 || Api.Scale(10, 2.0f) != 20)
        {
            return 1;
        }

        Box box = default;
        box.W = 6;
        box.H = 7;
        if (Api.Area(in box) != 42)
        {
            return 2;
        }

        Result<Box, StatusError> made = Api.Make();
        if (made.IsError || made.Value.W * made.Value.H != 12)
        {
            return 3;
        }

        Api.Open(out Stream stream);
        if (stream.Step(5) != 15 || stream.Position.Value != 15)
        {
            return 4;
        }

        int seen = 0;
        Api.Each((in Box item, ref Stream sink) =>
        {
            seen = item.W * item.H + sink.Step(1);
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

        int* memory = stackalloc int[3];
        Span<int> numbers = new Span<int>(memory, 3);
        numbers[0] = 1;
        numbers[1] = 2;
        numbers[2] = 3;
        List list = default;
        list = list.WithItems(numbers).WithOn(true);
        if (!list.On() || list.Items().Length != 3 || Api.Sum(in list) != 6)
        {
            return 12;
        }

        list = list.WithOn(false);
        if (Api.Sum(in list) != -6)
        {
            return 13;
        }

        Ticker ticker = default;
        Desc desc = default;
        desc = desc.WithUser(Interface<IDesc>.Of(ref ticker));
        Ctx ctx = default;
        if (Api.DescRun(in desc, ref ctx) != 3 || ctx.Tick != 3 || ticker.Finished != 1)
        {
            return 14;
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
