#pragma once
#include <stdbool.h>
#include <stddef.h>
#include <stdint.h>

typedef enum fm_status { FM_OK = 0, FM_BAD = 1 } fm_status;
typedef enum fm_mood { FM_MOOD_CALM, FM_MOOD_WILD } fm_mood;
typedef struct fm_pair { int32_t left; int32_t right; } fm_pair;
typedef struct fm_tab { int32_t base; int32_t (*value)(struct fm_tab *self, int32_t add); } fm_tab;

typedef void (*fm_cb_table)(void *user, fm_tab *tab);
typedef void (*fm_cb_pick)(void *user, fm_tab *first, fm_tab *second, fm_tab **picked);
typedef void (*fm_cb_seq)(void *user, const void *bytes, size_t size);
typedef void (*fm_cb_floats)(void *user, float *samples, uint32_t count);
typedef void (*fm_cb_pairs)(void *user, const fm_pair *pairs, int32_t count);
typedef fm_status (*fm_cb_out)(void *user, bool *runs, int32_t *total, fm_mood *mood, fm_pair *pair);
typedef void (*fm_cb_maybe)(void *user, int32_t *value);
typedef void (*fm_cb_typed)(void *user, void *value, const void *input);

void fm_give_table(fm_cb_table fn, void *user);
int32_t fm_pick(fm_cb_pick fn, void *user);
void fm_give_bytes(fm_cb_seq fn, void *user);
int32_t fm_fill_floats(fm_cb_floats fn, void *user);
void fm_give_pairs(fm_cb_pairs fn, void *user);
int32_t fm_ask(fm_cb_out fn, void *user);
int32_t fm_maybe(fm_cb_maybe fn, void *user);
int32_t fm_left(int32_t expected);
int32_t fm_typed(fm_cb_typed fn, void *user);
int32_t fm_pair_sum(const fm_pair *pair);

void fm_once(fm_cb_seq step, fm_cb_floats done, void *user);

typedef struct fm_dev fm_dev;
fm_dev *fm_dev_open(void);
void fm_dev_close(fm_dev *dev);
void fm_dev_listen(fm_dev *dev, fm_cb_seq fn, void *user);
void fm_dev_emit(fm_dev *dev);

void fm_watch(int32_t slot, fm_cb_out fn, void *user);
void fm_unwatch(int32_t slot);
int32_t fm_poke(int32_t slot);

typedef struct fm_host {
    void (*feed)(struct fm_host *self, fm_cb_seq fn, void *user);
    fm_status (*query)(struct fm_host *self, fm_cb_out fn, void *user);
    void (*later)(struct fm_host *self, fm_cb_seq fn, void *user);
    void (*listen)(struct fm_host *self, fm_cb_table fn, void *user);
    void (*fire)(struct fm_host *self);
} fm_host;
fm_host *fm_host_new(void);

typedef struct fm_store {
    void *(*at)(struct fm_store *self, int32_t index);
    const void *(*peek)(struct fm_store *self, int32_t index);
} fm_store;
fm_store *fm_store_new(void);
int32_t fm_store_drive(fm_store *store);

typedef struct fm_sink {
    fm_status (*make)(struct fm_sink *self, int32_t seed, int32_t *value);
    fm_status (*split)(struct fm_sink *self, int32_t seed, int32_t *low, int32_t *high);
    void (*note)(struct fm_sink *self, int32_t *seen);
    int32_t (*count)(struct fm_sink *self);
    fm_status (*tabs)(struct fm_sink *self, int32_t seed, fm_tab **first, fm_tab **second);
    fm_status (*map)(struct fm_sink *self, int32_t seed, void **data);
    fm_status (*pair)(struct fm_sink *self, int32_t seed, fm_pair *pair);
    void (*look)(struct fm_sink *self, void **data);
} fm_sink;
int32_t fm_sink_drive(fm_sink *sink);
int32_t fm_sink_throws(fm_sink *sink);
int32_t fm_sink_thrown(void);

typedef struct fm_pix { int32_t w; int32_t h; } fm_pix;
typedef struct fm_alpha {
    fm_pix *(*take)(struct fm_alpha *self);
    void (*drop)(struct fm_alpha *self, fm_pix *pix);
} fm_alpha;
typedef struct fm_beta {
    fm_pix *(*take)(struct fm_beta *self);
    fm_status (*drop)(struct fm_beta *self, fm_pix *pix);
} fm_beta;
fm_alpha *fm_alpha_new(void);
fm_beta *fm_beta_new(void);
fm_pix *fm_pix_new(void);
void fm_pix_free(fm_pix *pix);
int32_t fm_pix_width(const fm_pix *pix);
int32_t fm_dropped(void);
int32_t fm_alpha_drive(fm_alpha *alpha);
int32_t fm_beta_drive(fm_beta *beta);

typedef struct fm_key fm_key;
typedef struct fm_ring {
    fm_status (*open)(struct fm_ring *self, fm_key **out_key);
    bool (*done)(struct fm_ring *self, fm_key *key);
    const fm_key *(*peek)(struct fm_ring *self);
} fm_ring;
typedef struct fm_entry { fm_key *key; int32_t rank; } fm_entry;
typedef void (*fm_cb_key)(void *user, fm_key *key);
typedef fm_status (*fm_cb_mint)(void *user, fm_key **out_key);
fm_key *fm_key_main(void);
int32_t fm_key_id(const fm_key *key);
int32_t fm_key_pair(fm_key *key, const fm_key *other);
void fm_key_get(fm_key **out_key);
void fm_keys(fm_cb_key fn, void *user);
int32_t fm_mint(fm_cb_mint fn, void *user);
fm_entry fm_entry_of(fm_key *key);
fm_ring *fm_ring_new(void);
int32_t fm_ring_drive(fm_ring *ring);

typedef struct fm_group { fm_key *const *items; int32_t count; } fm_group;
typedef struct fm_keyset {
    int32_t (*sum)(struct fm_keyset *self, fm_key *const *keys, int32_t count);
} fm_keyset;
typedef void (*fm_cb_keys)(void *user, fm_key *const *keys, int32_t count);
int32_t fm_count_keys(fm_key *const *keys, int32_t count);
fm_key *const *fm_key_list(int32_t *count);
int32_t fm_group_sum(const fm_group *group);
void fm_keys_each(fm_cb_keys fn, void *user);
int32_t fm_keyset_drive(fm_keyset *set);

typedef struct fm_lens {
    int32_t (*read)(struct fm_lens *self, const fm_pair *pair);
} fm_lens;
int32_t fm_lens_drive(fm_lens *reader);

typedef void (*fm_cb_flag)(void *user, int32_t *flag);
typedef struct fm_hook { fm_cb_flag flag; void *user; } fm_hook;
int32_t fm_hook_run(const fm_hook *hook);

typedef struct fm_grid { fm_mood moods[3]; fm_pair pairs[2]; fm_key *keys[2]; } fm_grid;
void fm_grid_fill(fm_grid *grid);
int32_t fm_grid_sum(const fm_grid *grid);

typedef struct fm_links {
    const fm_pair *first;
    fm_pair *second;
    const fm_pair *maybe;
    void *payload;
    const void *window;
    void **cols;
    uint32_t col_count;
    const char *const *files;
    uint32_t file_count;
} fm_links;
void fm_links_fill(fm_links *links);
int32_t fm_links_sum(const fm_links *links);

typedef void (*fm_cb_addresses)(void *user, void *const *items, int32_t count);
int32_t fm_addresses_sum(void *const *items, int32_t count);
void *const *fm_addresses(int32_t *count);
void fm_addresses_each(fm_cb_addresses fn, void *user);
typedef struct fm_places {
    int32_t (*take)(struct fm_places *self, void *const *items, int32_t count);
} fm_places;
int32_t fm_places_drive(fm_places *places);

typedef struct fm_renamer {
    fm_status (*rename)(struct fm_renamer *self, const char **name);
    int32_t (*limit)(struct fm_renamer *self);
} fm_renamer;
fm_status fm_rename(const char **name);
void fm_rename_maybe(const char **name);
int32_t fm_renamer_drive(fm_renamer *renamer);
typedef const char *fm_label;
void fm_relabel(fm_label *label);
typedef struct fm_lease { int32_t *count; void (*end)(int32_t *count); } fm_lease;
typedef struct fm_claim { int32_t *count; int32_t (*drop)(int32_t *count); } fm_claim;
void fm_lease_make(fm_lease *out);
void fm_claim_make(fm_claim *out);
int32_t fm_ended(void);

typedef struct fm_cmd fm_cmd;
fm_cmd *fm_cmd_new(int32_t id);
void fm_cmd_free(fm_cmd *cmd);
int32_t fm_cmd_id(const fm_cmd *cmd);
const fm_cmd *fm_cmd_main(void);
int32_t fm_cmd_sum(fm_cmd *const *cmds, int32_t count);
typedef struct fm_batch { fm_cmd *head; fm_cmd *const *items; int32_t count; } fm_batch;
int32_t fm_batch_sum(const fm_batch *batch);
typedef void (*fm_cb_cmd)(void *user, fm_cmd *cmd);
void fm_cmd_each(fm_cb_cmd fn, void *user);
typedef struct fm_queue {
    fm_status (*current)(struct fm_queue *self, fm_cmd **out_cmd);
    int32_t (*submit)(struct fm_queue *self, fm_cmd *const *cmds, int32_t count);
} fm_queue;
fm_queue *fm_queue_new(void);
int32_t fm_queue_drive(fm_queue *queue);

typedef struct fm_keeper {
    fm_status (*keep)(struct fm_keeper *self, fm_cb_seq fn, void *user, int32_t accept);
    void (*fire)(struct fm_keeper *self);
    void (*maybe)(struct fm_keeper *self, fm_cb_seq fn, void *user);
} fm_keeper;
fm_keeper *fm_keeper_new(void);

typedef struct fm_pass_desc {
    void *user;
    int32_t (*record)(void *user, int32_t pass);
    void (*readback)(void *user, const void *bytes, size_t size);
} fm_pass_desc;
int32_t fm_pass_run(const fm_pass_desc *pass);

typedef struct fm_palette {
    fm_mood moods[4];
    uint32_t mood_count;
    fm_pair pairs[3];
    int32_t pair_count;
} fm_palette;
void fm_palette_fill(fm_palette *out);
int32_t fm_palette_sum(const fm_palette *palette);

typedef struct fm_note { void *handle; } fm_note;
typedef struct fm_note_handle { fm_note *ref; void (*destroy)(fm_note *self); } fm_note_handle;
typedef struct fm_binder {
    int32_t (*bind)(struct fm_binder *self, fm_note *const *notes, uint32_t note_count);
} fm_binder;
void fm_note_make(fm_note_handle *out);
int32_t fm_note_dropped(void);
int32_t fm_notes_sum(fm_note *const *notes, uint32_t note_count);
int32_t fm_binder_drive(fm_binder *binder);

int32_t fm_names_length(const char **names, int32_t count);
typedef struct fm_roster { const char **names; int32_t count; } fm_roster;
int32_t fm_roster_length(const fm_roster *roster);

typedef enum fm_probe { FM_PROBE_HIT, FM_PROBE_MISS, FM_PROBE_BAD } fm_probe;
typedef struct fm_stepper {
    fm_probe (*step)(struct fm_stepper *self, int32_t key);
} fm_stepper;
int32_t fm_stepper_drive(fm_stepper *stepper);

typedef struct fm_vec { int32_t x; int32_t y; } fm_vec;
fm_status fm_vec_find(int32_t key, fm_vec **out_found);
fm_status fm_vec_seek(int32_t key, const fm_vec **out_found);
void fm_vec_first(fm_vec **out_found);
fm_status fm_vec_lost(fm_vec **out_found);
int32_t fm_vec_total(void);
int32_t fm_vec_lose_requested(void);
typedef struct fm_finder {
    fm_status (*find)(struct fm_finder *self, int32_t key, fm_vec **found);
    fm_status (*maybe)(struct fm_finder *self, int32_t key, const fm_vec **found);
} fm_finder;
fm_finder *fm_finder_new(void);
int32_t fm_finder_drive(fm_finder *finder);
typedef fm_status (*fm_cb_locate)(void *user, fm_vec **found);
int32_t fm_vec_locate(fm_cb_locate fn, void *user);

typedef fm_status (*fm_cb_make)(void *user, fm_cmd **out_cmd);
int32_t fm_cmd_take(fm_cb_make fn, void *user);
int32_t fm_cmd_ended(void);
typedef fm_status (*fm_cb_offer)(void *user, fm_cmd **out_cmd);
int32_t fm_cmd_offer(fm_cb_offer fn, void *user);
typedef struct fm_minter {
    fm_status (*mint)(struct fm_minter *self, int32_t id, fm_cmd **first, fm_cmd **second);
    fm_status (*take)(struct fm_minter *self, int32_t id, fm_cmd **out);
} fm_minter;
int32_t fm_minter_drive(fm_minter *minter, int32_t id);
int32_t fm_minter_unasked(fm_minter *minter, int32_t id);

typedef int32_t (*fm_cb_tabs)(void *user, fm_tab *const *tabs, int32_t count);
int32_t fm_tabs_each(fm_cb_tabs fn, void *user);
typedef struct fm_feeder {
    int32_t (*tabs)(struct fm_feeder *self, fm_cb_tabs fn, void *user);
    int32_t (*take)(struct fm_feeder *self, fm_cb_make fn, void *user);
} fm_feeder;
fm_feeder *fm_feeder_new(void);

typedef int32_t (*fm_cb_names)(void *user, const char *const *names, unsigned long count);
typedef int32_t (*fm_cb_labels)(void *user, char **names, int32_t count);
int32_t fm_names_each(fm_cb_names fn, void *user);
int32_t fm_labels_each(fm_cb_labels fn, void *user);

typedef int32_t (*fm_cb_object)(void *user, void *object, int32_t add);
int32_t fm_tab_visit(fm_cb_object fn, void *user);
typedef int32_t (*fm_cb_peek)(void *user, void *object);
int32_t fm_tab_peek(fm_cb_peek fn, void *user);

fm_status fm_vec_both(fm_vec **out_first, const fm_vec **out_second);
int32_t fm_vec_count(fm_vec **out_found);
fm_probe fm_vec_probe(int32_t key, fm_vec **out_found);
typedef struct fm_pool {
    fm_status (*both)(struct fm_pool *self, fm_vec **first, const fm_vec **second);
    int32_t (*count)(struct fm_pool *self, fm_vec **found);
    fm_probe (*probe)(struct fm_pool *self, int32_t key, fm_vec **found);
} fm_pool;
fm_pool *fm_pool_new(void);
int32_t fm_pool_drive(fm_pool *pool);
typedef fm_status (*fm_cb_gather)(void *user, fm_vec **first, const fm_vec **second);
int32_t fm_vec_gather(fm_cb_gather fn, void *user);
typedef int32_t (*fm_cb_tally)(void *user, fm_vec **found);
int32_t fm_vec_tally(fm_cb_tally fn, void *user);
typedef fm_probe (*fm_cb_scout)(void *user, fm_vec **found);
int32_t fm_vec_scout(fm_cb_scout fn, void *user);
