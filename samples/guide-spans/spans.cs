using Std;

static class Program
{
    static int Sum(ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }

    static Result Main()
    {
        ReadOnlySpan<int> numbers = [4, 8, 15, 16, 23, 42];
        Console.WriteLine($"all {Sum(numbers)}").Try();
        Console.WriteLine($"first three {Sum(numbers[..3])}").Try();
        Console.WriteLine($"last two {Sum(numbers[^2..])}").Try();
        return default;
    }
}
