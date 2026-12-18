using System;
using CDelta;

class OnAttribute<T> : Attribute
{
}

struct Hit
{
    public int Damage;
}

delegate void Behaviour<T>(ref T node);

unsafe delegate void Handler(void* node, int amount);

delegate int Reader<T>(in T node);

delegate int Plain(int value);

struct Enemy
{
    public int Health;

    public void Update() => Health += 1;

    [On<Hit>]
    public void Damage(int amount) => Health -= amount;

    public readonly int Look() => Health;

    public static int Twice(int value) => value * 2;
}

struct Box<T>
{
    public T Value;

    public int Same(int value) => value;

    public static int Twice(int value) => value + value;
}

static class Program
{
    static int Describe()
    {
        var methods = TypeInfo.Of<Enemy>().Methods;
        int total = methods.Length * 1000;
        foreach (var method in methods)
        {
            total += method.Parameters.Length * 100;
            total += method.IsStatic ? 10 : 0;
            total += method.Attributes.Length;
        }

        return total + TypeInfo.Of<Box<int>>().Methods.Length;
    }

    public static readonly int Described = Describe();

    static Plain Static() => TypeInfo.Of<Enemy>().Methods[3].As<Plain>();

    public static readonly Plain Doubler = Static();

    static unsafe int Run()
    {
        var enemy = new Enemy { Health = 50 };
        foreach (var method in TypeInfo.Of<Enemy>().Methods)
        {
            if (method.Name[0] == (byte)'U') method.As<Behaviour<Enemy>>()(ref enemy);
            if (method.Name[0] == (byte)'L')
            {
                enemy.Health += method.As<Reader<Enemy>>()(in enemy) - enemy.Health;
            }

            foreach (var attribute in method.Attributes)
            {
                if (attribute.Type.TypeArguments[0] == TypeInfo.Of<Hit>())
                    method.As<Handler>()(&enemy, 9);
            }
        }

        return enemy.Health;
    }

    static int Main() => Described == 4213 && Doubler(21) == 42 && Run() == 42 ? 42 : 1;
}
