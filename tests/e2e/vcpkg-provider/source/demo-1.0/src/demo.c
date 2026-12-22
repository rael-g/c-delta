#include "demo.h"

#ifdef DEMO_EXTRA
int demo_value(void) { return 40; }
#else
int demo_value(void) { return 30; }
#endif
