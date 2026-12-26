#pragma once
#include <stddef.h>
typedef enum cv_status { CV_OK, CV_BAD } cv_status;
typedef struct cv_tab { int (*value)(struct cv_tab *self); } cv_tab;
typedef void (*cv_cb_table)(void *user, cv_tab *tab);
typedef void (*cv_cb_seq)(void *user, const void *bytes, size_t size);
typedef cv_status (*cv_cb_out)(void *user, _Bool *out_runs, cv_tab **out_tab);
typedef void (*cv_cb_typed)(void *user, void *value);
typedef void (*cv_cb_texts)(void *user, const char *text, size_t length);
typedef void (*cv_cb_line)(const char *line);
typedef struct cv_store { void *(*at)(struct cv_store *self, int index); } cv_store;
void cv_keep(cv_store *store);
typedef struct cv_maker { cv_status (*make)(struct cv_maker *self, int *first, int *second); } cv_maker;
void cv_drive(cv_maker *maker);
void cv_table(cv_cb_table fn, void *user);
void cv_seq(cv_cb_seq fn, void *user);
void cv_out(cv_cb_out fn, void *user);
void cv_typed(cv_cb_typed fn, void *user);
void cv_texts(cv_cb_texts fn, void *user);
void cv_line(cv_cb_line fn);
typedef void (*cv_cb_names)(void *user, const char *const *names, unsigned long count);
typedef void (*cv_cb_labels)(void *user, char **names, int count);
void cv_names(cv_cb_names fn, void *user);
void cv_labels(cv_cb_labels fn, void *user);
typedef void (*cv_cb_tabs)(void *user, cv_tab *const *tabs, int count);
typedef void (*cv_cb_slots)(void *user, cv_tab **tabs, int count);
void cv_tabs(cv_cb_tabs fn, void *user);
void cv_slots(cv_cb_slots fn, void *user);
