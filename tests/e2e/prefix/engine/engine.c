#define _GNU_SOURCE
#include <dlfcn.h>
#include <libgen.h>
#include <limits.h>
#include <stdio.h>
#include <string.h>
#include <unistd.h>
#include "dep.h"

int main(void)
{
    char self[PATH_MAX];
    ssize_t length = readlink("/proc/self/exe", self, sizeof self - 1);
    if (length < 0) return 1;
    self[length] = 0;
    char path[PATH_MAX];
    snprintf(path, sizeof path, "%s/../lib/libplugin.so", dirname(self));
    void *plugin = dlopen(path, RTLD_NOW);
    if (!plugin) { fprintf(stderr, "%s\n", dlerror()); return 2; }
    int (*value)(void) = (int (*)(void))dlsym(plugin, "plugin_value");
    if (!value) return 3;
    return value() == dep_value() + 2 ? 42 : 4;
}
