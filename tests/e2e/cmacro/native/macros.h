extern int counter;

#define ADD(a, b) ((a) + (b))
#define MAX(a, b) ((a) > (b) ? (a) : (b))
#define SWAP_INTS(a, b) do { int swapped = (a); (a) = (b); (b) = swapped; } while (0)
#define BUMP(p) ((p)++)
#define NULL_INT ((int *)0)
#define COUNTER_ADDRESS (&counter)
