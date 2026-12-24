using CDelta.Frontend.CSharp;
using Microsoft.CodeAnalysis;

namespace CDelta.Frontend.CSharp.Tests;

public sealed class StoredArrayDiagnosticsTests
{
    private const string CorelibFileName = "CDelta.Corelib.dll";

    [Fact]
    public void AStructWithOnlyArrayInitializersNeedsNoConstructor()
    {
        Assert.Empty(Reported("""
            struct Cells
            {
                public int[] Items = new int[4];
                public byte[] Marks = [1, 2];
            }
            """, "CS8983"));
    }

    [Fact]
    public void AnotherInitializerStillNeedsAConstructor()
    {
        Assert.Single(Reported("""
            struct Cells
            {
                public int Count = 1;
                public int[] Items = new int[4];
            }
            """, "CS8983"));
    }

    [Fact]
    public void AStoredArrayFieldIsNotReportedAsNeverAssigned()
    {
        Assert.DoesNotContain(Reported("""
            struct Cells
            {
                public int[] Items = new int[4];
                public int Other;
            }
            """, "CS0649"), line => line.Contains("Items", StringComparison.Ordinal));
    }

    [Fact]
    public void AFieldOfAStructThatStoresArraysIsNotReportedAsNeverAssigned()
    {
        Assert.Empty(Reported("""
            struct Cells
            {
                public int[] Items = new int[4];
            }

            struct View
            {
                public Cells Slot;
            }
            """, "CS0649"));
    }

    [Fact]
    public void AFieldOfAStructThatStoresArraysOfDelegatesIsNotReportedAsNeverAssigned()
    {
        Assert.DoesNotContain(Reported("""
            struct Rule
            {
                public Action Handler;
            }

            struct When
            {
                public Rule[] Rules = new Rule[2];
            }

            struct View
            {
                public When Slot;
            }
            """, "CS0649"), line => line.Contains("Slot", StringComparison.Ordinal));
    }

    [Fact]
    public void ARealUnassignedFieldIsStillReported()
    {
        Assert.Single(Reported("""
            struct Cells
            {
                public int[] Items = new int[4];
                public int Other;
            }
            """, "CS0649"), line => line.Contains("Other", StringComparison.Ordinal));
    }

    [Fact]
    public void AddressesOfAStructThatOnlyStoresArraysAreNotManaged()
    {
        Assert.Empty(Reported("""
            struct Frame
            {
                public byte[] Data = new byte[8];
            }

            struct Pair
            {
                public Frame Left;
                public long[] Slots = new long[2];
            }

            static unsafe class M
            {
                static int F(Pair pair, Frame* frame) => sizeof(Pair) + (int)(&pair)->Slots[0] + (int)(&pair.Left)->Data[0];
            }
            """, "CS8500"));
    }

    [Fact]
    public void PointersInFunctionPointerTypesFollowTheSameRule()
    {
        Assert.Empty(Reported("""
            struct Frame
            {
                public byte[] Data = new byte[8];
            }

            unsafe struct Table
            {
                public delegate*<delegate*<Frame*, void>, Frame*> Pick;
            }
            """, "CS8500"));
    }

    [Fact]
    public void PointersToAReferenceInFunctionPointerTypesStayManaged()
    {
        Assert.NotEmpty(Reported("""
            class Node
            {
            }

            struct Holder
            {
                public Node Next;
                public byte[] Data = new byte[2];
            }

            unsafe struct Table
            {
                public delegate*<Holder*, void> Visit;
            }
            """, "CS8500"));
    }

    [Fact]
    public void AddressesOfAStructThatHoldsAReferenceStayManaged()
    {
        Assert.NotEmpty(Reported("""
            class Node
            {
            }

            struct Holder
            {
                public Node Next;
                public byte[] Data = new byte[2];
            }

            static unsafe class M
            {
                static int F(Holder* holder) => 0;
            }
            """, "CS8500"));
    }

    [Fact]
    public void TheBindingOfAProjectAppliesTheFilters()
    {
        var bag = new CDelta.Diagnostics.DiagnosticBag();
        var frontend = CSharpFrontend.Create(
            [new SourceInput("probe.cs", "probe.cs", """
                struct Frame
                {
                    public int Tag;
                    public byte[] Data = new byte[8];
                }

                struct View
                {
                    public Frame Slot;
                }

                static unsafe class M
                {
                    static int F(Frame* frame) => frame->Tag + sizeof(Frame);
                }
                """)],
            Path.Combine(AppContext.BaseDirectory, CorelibFileName),
            "Probe",
            [],
            [],
            bag);
        Assert.Empty(frontend.BindingErrors);
    }

    private static List<string> Reported(string source, string id)
    {
        MetadataReference corelib = MetadataReference.CreateFromFile(Path.Combine(AppContext.BaseDirectory, CorelibFileName));
        Microsoft.CodeAnalysis.CSharp.CSharpCompilation compilation = CompilationFactory.Create(
            [new SourceInput("probe.cs", "probe.cs", source)],
            corelib,
            "Probe",
            [],
            []);
        return [.. compilation.GetDiagnostics()
            .Where(d => d.Id == id && StoredArrayDiagnostics.Reports(compilation, d))
            .Select(d => d.ToString())];
    }
}
