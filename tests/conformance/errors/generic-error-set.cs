using CDelta;

enum Wrong { First, Second }

enum Other { Third, Second }

static class Program
{
    static Result<int, E> Reject<E>(E error) where E : struct, Enum => error;

    static Result<int, E> Accept<E>(int value) where E : struct, Enum => value;

    static Error Widen<E>(E error) where E : struct, Enum => Fail(error);

    static E Back<E>(Result<int, E> result) where E : struct, Enum => result.Error;

    static int Main()
    {
        Result<int, Wrong> wrong = Reject(Wrong.Second);
        Result<int, Other> other = Reject(Other.Second);
        int total = Back(wrong) == Wrong.Second ? 1 : 0;
        total += Back(other) == Other.Second ? 2 : 0;
        total += Widen(wrong.Error).Name.Length;
        total += Accept<Other>(10).Value;
        total += Widen(Other.Third).Name.Length;
        return total;
    }
}
