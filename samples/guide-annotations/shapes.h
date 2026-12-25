#ifndef SHAPES_H
#define SHAPES_H

#include <stddef.h>
#include <stdint.h>

/** @ann status(type: sh_status, success: SH_OK) */
typedef enum sh_status { SH_OK = 0, SH_EMPTY = 1, SH_BAD_TEXT = 2 } sh_status;

typedef enum sh_kind { SH_KIND_SQUARE = 0, SH_KIND_CIRCLE = 1 } sh_kind;

/** @ann flags(type: sh_style) */
typedef enum sh_style { SH_STYLE_NONE = 0, SH_STYLE_FILLED = 1, SH_STYLE_DASHED = 2 } sh_style;

typedef struct sh_point {
    int x;
    int y;
} sh_point;

typedef struct sh_canvas sh_canvas;

/**
 * Makes a canvas the caller ends with sh_canvas_free.
 * @ann owned(release: sh_canvas_free)
 */
sh_canvas *sh_canvas_new(int width, int height);

/**
 * Ends a canvas.
 * @ann canvas: consumes
 */
void sh_canvas_free(sh_canvas *canvas);

/**
 * Opens a canvas by name, or gives null when there is none.
 * @ann owned(release: sh_canvas_free)
 * @ann optional
 * @ann name: text
 */
sh_canvas *sh_canvas_open(const char *name);

/**
 * The canvas's name, valid while the canvas lives.
 * @ann text
 */
const char *sh_canvas_name(const sh_canvas *canvas);

/**
 * Whether the canvas holds no point.
 * @ann bool
 */
int sh_canvas_empty(const sh_canvas *canvas);

/**
 * Adds points, styled.
 * @ann points: sequence(count: count)
 * @ann style: flags(type: sh_style)
 */
sh_status sh_canvas_add(sh_canvas *canvas, const sh_point *points, size_t count, int style);

/**
 * The point nearest to the origin.
 * @param[out] nearest receives the point
 */
sh_status sh_canvas_nearest(const sh_canvas *canvas, sh_point *nearest);

/**
 * Writes the x of each point into xs, up to its capacity, and gives how many it wrote.
 * @ann xs: sequence(count: capacity)
 */
size_t sh_canvas_xs(const sh_canvas *canvas, int *xs, size_t capacity);

/**
 * Calls visit for each point, until it returns nonzero.
 * @ann visit: stop(when: nonzero)
 * @ann context: context(callback: visit, index: 0, scope: call)
 */
void sh_canvas_each(const sh_canvas *canvas, int (*visit)(void *context, sh_point point),
                    void *context);

/**
 * Parses a decimal number.
 * @param[out] value receives the number
 * @ann text: text
 */
sh_status sh_parse(const char *text, int *value);

/**
 * The kind of shape a name stands for.
 * @ann enum(type: sh_kind)
 * @ann name: text
 */
int sh_kind_of(const char *name);

/**
 * Scales a value.
 * @ann factor: default(value: 2)
 */
int sh_scale(int value, int factor);

/**
 * A shape, a table of function pointers that C or the program implements.
 * @ann table(self: self)
 */
typedef struct sh_shape {
    int (*area)(const struct sh_shape *self);
    sh_status (*rename)(struct sh_shape *self, const char *name);
} sh_shape;

/** The sum of the areas of the shapes. */
int sh_total_area(const sh_shape *first, const sh_shape *second);

#endif
