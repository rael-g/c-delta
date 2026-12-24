#include <zlib.h>

#ifdef _WIN32
void probe_narrow(int value);
#else
void probe_narrow(long value);
#endif

void probe_same(uLong value);
