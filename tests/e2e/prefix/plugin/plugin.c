#include "dep.h"
#include "plugin.h"
int plugin_value(void) { return dep_value() + 2; }
