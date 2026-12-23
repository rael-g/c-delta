#define _GNU_SOURCE
#include <stdio.h>
#include <string.h>
#include "load.h"

#ifdef _WIN32
#include <windows.h>
#define PLUGIN "plugin.dll"
#define SEPARATOR '\\'
#else
#include <dlfcn.h>
#include <unistd.h>
#define PLUGIN "../lib/libplugin.so"
#define SEPARATOR '/'
#endif
#define ASSET "../share/engine/assets/level.txt"

enum { PATH_CAPACITY = 4096 };

static int beside_the_program(const char *relative, char *path)
{
#ifdef _WIN32
    DWORD length = GetModuleFileNameA(NULL, path, PATH_CAPACITY);
    if (length == 0 || length >= PATH_CAPACITY) return 0;
#else
    ssize_t length = readlink("/proc/self/exe", path, PATH_CAPACITY - 1);
    if (length < 0) return 0;
    path[length] = 0;
#endif
    char *end = strrchr(path, SEPARATOR);
    if (!end || (size_t)(end + 1 - path) + strlen(relative) >= PATH_CAPACITY) return 0;
    strcpy(end + 1, relative);
    return 1;
}

int plugin_loaded(void)
{
    char path[PATH_CAPACITY];
    if (!beside_the_program(PLUGIN, path)) return 0;
#ifdef _WIN32
    HMODULE plugin = LoadLibraryA(path);
    if (!plugin) return 0;
    int (*value)(void) = (int (*)(void))(void *)GetProcAddress(plugin, "plugin_value");
#else
    void *plugin = dlopen(path, RTLD_NOW);
    if (!plugin) return 0;
    int (*value)(void) = (int (*)(void))dlsym(plugin, "plugin_value");
#endif
    return value ? value() : 0;
}

int asset_read(void)
{
    char path[PATH_CAPACITY];
    int level = 0;
    if (!beside_the_program(ASSET, path)) return 0;
    FILE *file = fopen(path, "r");
    if (!file) return 0;
    if (fscanf(file, "%d", &level) != 1) level = 0;
    fclose(file);
    return level;
}
