static class Handlers
{
    [Interrupt(InterruptKind.Irq)] public static void Fine() { }

    [Interrupt(InterruptKind.Irq)] public static int Returns() { return 0; }

    [Interrupt(InterruptKind.Machine)] public static void Takes(int vector) { }

    [Interrupt(InterruptKind.Irq)] public void Instance() { }
}
