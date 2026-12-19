#define _POSIX_C_SOURCE 200809L
#include <stdio.h>
#include <string.h>
#include <unistd.h>

enum { PathCapacity = 4096 };

int main(void)
{
    char path[PathCapacity];
    ssize_t length = readlink("/proc/self/exe", path, sizeof path - 1);
    if (length < 0)
    {
        return 1;
    }

    path[length] = 0;
    strcpy(strrchr(path, '/') + 1, "assets/data.txt");
    FILE *file = fopen(path, "r");
    if (file == NULL)
    {
        return 2;
    }

    char line[64];
    if (fgets(line, sizeof line, file) != NULL)
    {
        fputs(line, stdout);
    }

    fclose(file);
    return 0;
}
