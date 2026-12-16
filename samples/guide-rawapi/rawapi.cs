using Std;

static unsafe class Raw
{
    public static int Sum(int* values, int count)
    {
        int total = 0;
        for (int i = 0; i < count; i++)
        {
            total += values[i];
        }

        return total;
    }
}

static class Safe
{
    public static int Sum(ReadOnlySpan<int> values)
    {
        int total = 0;
        foreach (int value in values)
        {
            total += value;
        }

        return total;
    }
}

static unsafe class Program
{
    static Result Main()
    {
        ReadOnlySpan<int> numbers = [1, 2, 3, 4];
        fixed (int* start = numbers)
        {
            Console.WriteLine($"raw {Raw.Sum(start, numbers.Length)}").Try();
        }

        Console.WriteLine($"safe {Safe.Sum(numbers)}").Try();
        return default;
    }
}
