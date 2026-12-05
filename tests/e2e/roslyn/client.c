#include <stdio.h>
#include <stdlib.h>
#include <string.h>

void *cdr_open(const char *lib, const char *project);
void cdr_change(void *session, const char *path, const char *text);
char *cdr_diagnostics(void *session, const char *path);
char *cdr_ir(void *session);
void cdr_free(char *text);
void cdr_close(void *session);

static const char appended[] = "\nstatic class AppendedByTheSession { }\n";

static char *changed(const char *path)
{
    FILE *file = fopen(path, "rb");
    if (!file) exit(2);
    fseek(file, 0, SEEK_END);
    long length = ftell(file);
    rewind(file);
    char *text = malloc((size_t)length + sizeof appended);
    if (!text || fread(text, 1, (size_t)length, file) != (size_t)length) exit(2);
    memcpy(text + length, appended, sizeof appended);
    fclose(file);
    return text;
}

static void report(void *session, FILE *output)
{
    char *diagnostics = cdr_diagnostics(session, NULL);
    char *ir = cdr_ir(session);
    fputs(diagnostics, output);
    fputs(ir, output);
    cdr_free(diagnostics);
    cdr_free(ir);
}

int main(int argc, char **argv)
{
    for (int i = 2; i + 1 < argc; i += 2)
    {
        void *session = cdr_open(argv[1], argv[i]);
        if (!session) return 1;
        char path[4096];
        snprintf(path, sizeof path, "%s/native.txt", argv[i]);
        FILE *output = fopen(path, "wb");
        if (!output) return 2;
        report(session, output);
        char *text = changed(argv[i + 1]);
        cdr_change(session, argv[i + 1], text);
        report(session, output);
        free(text);
        fclose(output);
        cdr_close(session);
    }
    return 0;
}
