#include "shapes.h"

#include <stdlib.h>
#include <string.h>

enum { CANVAS_CAPACITY = 16, NAME_CAPACITY = 32, DECIMAL_BASE = 10 };

struct sh_canvas {
    char name[NAME_CAPACITY];
    sh_point points[CANVAS_CAPACITY];
    size_t count;
};

sh_canvas *sh_canvas_new(int width, int height) {
    sh_canvas *canvas = calloc(1, sizeof *canvas);
    if (canvas != NULL) {
        strcpy(canvas->name, width == height ? "square" : "plain");
    }
    return canvas;
}

void sh_canvas_free(sh_canvas *canvas) { free(canvas); }

sh_canvas *sh_canvas_open(const char *name) {
    if (strcmp(name, "default") != 0) {
        return NULL;
    }
    sh_canvas *canvas = sh_canvas_new(1, 1);
    if (canvas != NULL) {
        strcpy(canvas->name, "default");
    }
    return canvas;
}

const char *sh_canvas_name(const sh_canvas *canvas) { return canvas->name; }

int sh_canvas_empty(const sh_canvas *canvas) { return canvas->count == 0; }

sh_status sh_canvas_add(sh_canvas *canvas, const sh_point *points, size_t count, int style) {
    (void)style;
    for (size_t index = 0; index < count && canvas->count < CANVAS_CAPACITY; index++) {
        canvas->points[canvas->count++] = points[index];
    }
    return SH_OK;
}

sh_status sh_canvas_nearest(const sh_canvas *canvas, sh_point *nearest) {
    if (canvas->count == 0) {
        return SH_EMPTY;
    }
    sh_point best = canvas->points[0];
    for (size_t index = 1; index < canvas->count; index++) {
        sh_point point = canvas->points[index];
        if (point.x * point.x + point.y * point.y < best.x * best.x + best.y * best.y) {
            best = point;
        }
    }
    *nearest = best;
    return SH_OK;
}

size_t sh_canvas_xs(const sh_canvas *canvas, int *xs, size_t capacity) {
    size_t written = 0;
    for (; written < canvas->count && written < capacity; written++) {
        xs[written] = canvas->points[written].x;
    }
    return written;
}

void sh_canvas_each(const sh_canvas *canvas, int (*visit)(void *context, sh_point point),
                    void *context) {
    for (size_t index = 0; index < canvas->count; index++) {
        if (visit(context, canvas->points[index]) != 0) {
            return;
        }
    }
}

sh_status sh_parse(const char *text, int *value) {
    char *end;
    long parsed = strtol(text, &end, DECIMAL_BASE);
    if (end == text || *end != '\0') {
        return SH_BAD_TEXT;
    }
    *value = (int)parsed;
    return SH_OK;
}

int sh_kind_of(const char *name) {
    return strcmp(name, "circle") == 0 ? SH_KIND_CIRCLE : SH_KIND_SQUARE;
}

int sh_scale(int value, int factor) { return value * factor; }

int sh_total_area(const sh_shape *first, const sh_shape *second) {
    return first->area(first) + second->area(second);
}
