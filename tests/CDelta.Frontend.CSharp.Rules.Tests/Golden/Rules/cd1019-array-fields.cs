struct Cells
{
    public int[] NoInitializer;
    public int[] Runtime = new int[Size()];
    public int[] Shared = Source;

    public Cells()
    {
    }

    static int Size() => 4;

    public static readonly int[] Source = [1];
}
