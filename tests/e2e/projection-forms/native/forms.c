#include "forms.h"
#include <stdio.h>

#include <stdlib.h>
#include <string.h>

static int32_t tab_value(fm_tab *self, int32_t add) { return self->base + add; }

static fm_tab first_tab = {40, tab_value};
static fm_tab second_tab = {70, tab_value};

void fm_give_table(fm_cb_table fn, void *user) { fn(user, &first_tab); }

int32_t fm_pick(fm_cb_pick fn, void *user)
{
    fm_tab *picked = NULL;
    fn(user, &first_tab, &second_tab, &picked);
    return picked == NULL ? -1 : picked->value(picked, 1);
}

void fm_give_bytes(fm_cb_seq fn, void *user)
{
    fn(user, "abc", 3);
    fn(user, NULL, 0);
}

int32_t fm_fill_floats(fm_cb_floats fn, void *user)
{
    float samples[3] = {1.0f, 2.0f, 3.0f};
    fn(user, samples, 3);
    return (int32_t)(samples[0] + samples[1] + samples[2]);
}

void fm_give_pairs(fm_cb_pairs fn, void *user)
{
    fm_pair pairs[2] = {{1, 2}, {3, 4}};
    fn(user, pairs, 2);
}

static int32_t left;

int32_t fm_left(int32_t expected)
{
    if (left != expected) {
        fprintf(stderr, "a failed callback left %d, expected %d\n", (int)left, (int)expected);
    }
    return left == expected;
}

int32_t fm_ask(fm_cb_out fn, void *user)
{
    bool runs = true;
    int32_t total = 77;
    fm_mood mood = FM_MOOD_WILD;
    fm_pair pair = {7, 7};
    if (fn(user, &runs, &total, &mood, &pair) != FM_OK) {
        left = -1 - (runs * 100000 + total * 1000 + (int32_t)mood * 100 + pair.left * 10 + pair.right);
        return left;
    }
    left = (runs ? 1000 : 0) + total * 100 + (int32_t)mood * 10 + pair.right;
    return left;
}

int32_t fm_maybe(fm_cb_maybe fn, void *user)
{
    int32_t value = 5;
    fn(user, &value);
    fn(user, NULL);
    left = value;
    return value;
}

int32_t fm_typed(fm_cb_typed fn, void *user)
{
    int32_t value = 3;
    const int32_t input = 4;
    fn(user, &value, &input);
    return value;
}

int32_t fm_pair_sum(const fm_pair *pair) { return pair->left + pair->right; }

void fm_once(fm_cb_seq step, fm_cb_floats done, void *user)
{
    float samples[2] = {4.0f, 5.0f};
    step(user, "ab", 2);
    step(user, "c", 1);
    done(user, samples, 2);
}

struct fm_dev {
    fm_cb_seq listener;
    void *user;
};

static fm_dev only_dev;

fm_dev *fm_dev_open(void) { return &only_dev; }

void fm_dev_close(fm_dev *dev) { dev->listener = NULL; }

void fm_dev_listen(fm_dev *dev, fm_cb_seq fn, void *user)
{
    dev->listener = fn;
    dev->user = user;
}

void fm_dev_emit(fm_dev *dev) { dev->listener(dev->user, "xyz", 3); }

#define WATCHES 4

static fm_cb_out watchers[WATCHES];
static void *watcher_users[WATCHES];

void fm_watch(int32_t slot, fm_cb_out fn, void *user)
{
    watchers[slot] = fn;
    watcher_users[slot] = user;
}

void fm_unwatch(int32_t slot) { watchers[slot] = NULL; }

int32_t fm_poke(int32_t slot) { return watchers[slot] == NULL ? -2 : fm_ask(watchers[slot], watcher_users[slot]); }

static fm_cb_table host_listener;
static void *host_user;

static void host_feed(fm_host *self, fm_cb_seq fn, void *user)
{
    (void)self;
    fm_give_bytes(fn, user);
}

static fm_status host_query(fm_host *self, fm_cb_out fn, void *user)
{
    (void)self;
    return fm_ask(fn, user) == 1213 ? FM_OK : FM_BAD;
}

static void host_later(fm_host *self, fm_cb_seq fn, void *user)
{
    (void)self;
    fn(user, "de", 2);
}

static void host_listen(fm_host *self, fm_cb_table fn, void *user)
{
    (void)self;
    host_listener = fn;
    host_user = user;
}

static void host_fire(fm_host *self)
{
    (void)self;
    host_listener(host_user, &second_tab);
}

static fm_host host = {host_feed, host_query, host_later, host_listen, host_fire};

fm_host *fm_host_new(void) { return &host; }

static int32_t cells[2] = {1, 2};

static void *store_at(fm_store *self, int32_t index)
{
    (void)self;
    return &cells[index];
}

static const void *store_peek(fm_store *self, int32_t index)
{
    (void)self;
    return &cells[index];
}

static fm_store store_table = {store_at, store_peek};

fm_store *fm_store_new(void) { return &store_table; }

int32_t fm_store_drive(fm_store *store)
{
    int32_t *cell = store->at(store, 1);
    *cell += 100;
    return *(const int32_t *)store->peek(store, 1) * 10 + *(const int32_t *)store->peek(store, 0);
}

#define CHECK(condition) \
    do { \
        if (!(condition)) { \
            return __LINE__; \
        } \
    } while (0)

int32_t fm_sink_drive(fm_sink *sink)
{
    int32_t value = 99;
    CHECK(sink->make(sink, 5, &value) == FM_OK && value == 10);
    value = 99;
    CHECK(sink->make(sink, -1, &value) == FM_BAD && value == 0);
    value = 99;
    CHECK(sink->make(NULL, 5, &value) == FM_BAD && value == 0);

    int32_t low = 99;
    int32_t high = 99;
    CHECK(sink->split(sink, 7, &low, &high) == FM_OK && low == 7 && high == 8);
    low = 99;
    CHECK(sink->split(sink, 9, &low, NULL) == FM_OK && low == 9);
    low = 99;
    high = 99;
    CHECK(sink->split(sink, -1, &low, &high) == FM_BAD && low == 0 && high == 0);
    low = 99;
    CHECK(sink->split(sink, -1, &low, NULL) == FM_BAD && low == 0);
    low = 99;
    high = 99;
    CHECK(sink->split(NULL, 7, &low, &high) == FM_BAD && low == 0 && high == 0);

    int32_t seen = 99;
    sink->note(sink, &seen);
    CHECK(seen == 1);
    sink->note(sink, NULL);
    seen = 99;
    sink->note(NULL, &seen);
    CHECK(seen == 0);
    sink->note(NULL, NULL);

    CHECK(sink->count(sink) == 8);
    CHECK(sink->count(NULL) == 0);

    fm_tab *first = NULL;
    fm_tab *second = NULL;
    CHECK(sink->tabs(sink, 1, &first, &second) == FM_OK);
    CHECK(first->value(first, 1) == 41 && second->value(second, 1) == 71);
    first = NULL;
    CHECK(sink->tabs(sink, 1, &first, NULL) == FM_OK && first->value(first, 2) == 42);
    CHECK(sink->tabs(sink, -1, &first, &second) == FM_BAD && first == NULL && second == NULL);

    void *data = NULL;
    CHECK(sink->map(sink, 4, &data) == FM_OK && *(int32_t *)data == 4);
    CHECK(sink->map(sink, -1, &data) == FM_BAD && data == NULL);

    fm_pair pair = {9, 9};
    CHECK(sink->pair(sink, 2, &pair) == FM_OK && pair.left == 2 && pair.right == 3);
    CHECK(sink->pair(sink, -1, &pair) == FM_BAD && pair.left == 0 && pair.right == 0);
    data = NULL;
    sink->look(sink, &data);
    CHECK(*(int32_t *)data == 4);
    sink->look(sink, NULL);
    return 0;
}

static int32_t thrown_zeroed;

int32_t fm_sink_throws(fm_sink *sink)
{
    int32_t low = 99;
    int32_t high = 99;
    fm_status status = sink->split(sink, -2, &low, &high);
    thrown_zeroed = status == FM_BAD && low == 0 && high == 0;
    return thrown_zeroed;
}

int32_t fm_sink_thrown(void) { return thrown_zeroed; }

static fm_pix alpha_pix = {10, 1};
static fm_pix beta_pix = {20, 2};
static fm_pix own_pix = {30, 3};
static int32_t dropped;

static fm_pix *alpha_take(fm_alpha *self)
{
    (void)self;
    return &alpha_pix;
}

static void alpha_drop(fm_alpha *self, fm_pix *pix)
{
    (void)self;
    dropped += pix == &alpha_pix ? 1 : 1000;
}

static fm_pix *beta_take(fm_beta *self)
{
    (void)self;
    return &beta_pix;
}

static fm_status beta_drop(fm_beta *self, fm_pix *pix)
{
    (void)self;
    dropped += pix == &beta_pix ? 10 : 1000;
    return FM_OK;
}

static fm_alpha alpha_table = {alpha_take, alpha_drop};
static fm_beta beta_table = {beta_take, beta_drop};

fm_alpha *fm_alpha_new(void) { return &alpha_table; }

fm_beta *fm_beta_new(void) { return &beta_table; }

fm_pix *fm_pix_new(void) { return &own_pix; }

void fm_pix_free(fm_pix *pix) { dropped += pix == &own_pix ? 100 : 1000; }

int32_t fm_pix_width(const fm_pix *pix) { return pix->w; }

int32_t fm_dropped(void) { return dropped; }

int32_t fm_alpha_drive(fm_alpha *alpha)
{
    fm_pix *pix = alpha->take(alpha);
    int32_t width = pix->w;
    alpha->drop(alpha, pix);
    return width;
}

int32_t fm_beta_drive(fm_beta *beta)
{
    fm_pix *pix = beta->take(beta);
    int32_t width = pix->w;
    return beta->drop(beta, pix) == FM_OK ? width : -1;
}

struct fm_key {
    int32_t id;
};

static fm_key main_key = {5};
static fm_key other_key = {6};

fm_key *fm_key_main(void) { return &main_key; }

int32_t fm_key_id(const fm_key *key) { return key->id; }

int32_t fm_key_pair(fm_key *key, const fm_key *other) { return key->id * 10 + (other == NULL ? 0 : other->id); }

void fm_key_get(fm_key **out_key) { *out_key = &other_key; }

void fm_keys(fm_cb_key fn, void *user) { fn(user, &other_key); }

int32_t fm_mint(fm_cb_mint fn, void *user)
{
    fm_key *key = &main_key;
    if (fn(user, &key) != FM_OK) {
        left = key == NULL ? -1 : -2;
    } else {
        left = key == NULL ? -1 : key->id;
    }
    return left;
}

fm_entry fm_entry_of(fm_key *key)
{
    fm_entry entry = {key, 3};
    return entry;
}

static fm_status ring_open(fm_ring *self, fm_key **out_key)
{
    (void)self;
    *out_key = &main_key;
    return FM_OK;
}

static bool ring_done(fm_ring *self, fm_key *key)
{
    (void)self;
    return key == &main_key;
}

static const fm_key *ring_peek(fm_ring *self)
{
    (void)self;
    return &other_key;
}

static fm_ring ring_table = {ring_open, ring_done, ring_peek};

fm_ring *fm_ring_new(void) { return &ring_table; }

int32_t fm_ring_drive(fm_ring *ring)
{
    fm_key *key = NULL;
    if (ring->open(ring, &key) != FM_OK || !ring->done(ring, key)) {
        return -1;
    }

    return key->id * 10 + ring->peek(ring)->id;
}

static fm_key *const both_keys[2] = {&main_key, &other_key};

int32_t fm_count_keys(fm_key *const *keys, int32_t count)
{
    int32_t sum = 0;
    for (int32_t i = 0; i < count; i++) {
        sum = sum * 10 + keys[i]->id;
    }

    return sum;
}

fm_key *const *fm_key_list(int32_t *count)
{
    *count = 2;
    return both_keys;
}

int32_t fm_group_sum(const fm_group *group) { return fm_count_keys(group->items, group->count); }

void fm_keys_each(fm_cb_keys fn, void *user) { fn(user, both_keys, 2); }

int32_t fm_keyset_drive(fm_keyset *set) { return set->sum(set, both_keys, 2); }

int32_t fm_lens_drive(fm_lens *reader)
{
    fm_pair pair = {3, 4};
    return reader->read(reader, &pair);
}

int32_t fm_hook_run(const fm_hook *hook)
{
    int32_t flag = 0;
    hook->flag(hook->user, &flag);
    return flag;
}

void fm_grid_fill(fm_grid *grid)
{
    *grid = (fm_grid){{FM_MOOD_WILD, FM_MOOD_CALM, FM_MOOD_WILD}, {{1, 2}, {3, 4}}, {&main_key, &other_key}};
}

int32_t fm_grid_sum(const fm_grid *grid)
{
    int32_t sum = 0;
    for (int i = 0; i < 3; i++) {
        sum += grid->moods[i] == FM_MOOD_WILD ? 1000 : 0;
    }

    for (int i = 0; i < 2; i++) {
        sum += grid->pairs[i].left * 100 + grid->pairs[i].right * 10;
        sum += grid->keys[i]->id;
    }

    return sum;
}

static const fm_pair link_first = {1, 2};
static fm_pair link_second = {3, 4};
static int32_t link_payload = 5;
static void *link_cols[2] = {(void *)1, (void *)2};
static const char *const link_files[2] = {"ab", "cde"};

void fm_links_fill(fm_links *links)
{
    *links = (fm_links){&link_first, &link_second, NULL, &link_payload, (void *)7, link_cols, 2, link_files, 2};
}

int32_t fm_links_sum(const fm_links *links)
{
    int32_t sum = links->first->left + links->second->right * 10;
    sum += links->maybe ? links->maybe->left * 100 : 0;
    sum += *(const int32_t *)links->payload * 1000;
    sum += (int32_t)(intptr_t)links->window * 10000;
    for (uint32_t i = 0; i < links->col_count; i++) {
        sum += (int32_t)(intptr_t)links->cols[i] * 100000;
    }

    for (uint32_t i = 0; i < links->file_count; i++) {
        for (const char *at = links->files[i]; *at != 0; at++) {
            sum += 1000000;
        }
    }

    return sum;
}

int32_t fm_addresses_sum(void *const *items, int32_t count)
{
    int32_t sum = 0;
    for (int32_t i = 0; i < count; i++) {
        sum = sum * 10 + (int32_t)(intptr_t)items[i];
    }

    return sum;
}

void *const *fm_addresses(int32_t *count)
{
    *count = 2;
    return link_cols;
}

void fm_addresses_each(fm_cb_addresses fn, void *user) { fn(user, link_cols, 2); }

int32_t fm_places_drive(fm_places *places) { return places->take(places, link_cols, 2); }

fm_status fm_rename(const char **name)
{
    if (strcmp(*name, "old") != 0) {
        return FM_BAD;
    }

    *name = "renamed";
    return FM_OK;
}

void fm_rename_maybe(const char **name) { *name = *name == NULL ? "set" : NULL; }

void fm_relabel(fm_label *label) { *label = (*label)[0] == 'a' ? "b" : "a"; }

static int32_t ended;
static void lease_end(int32_t *count) { *count += 1; }
static int32_t claim_drop(int32_t *count) { *count += 10; return 0; }
void fm_lease_make(fm_lease *out) { *out = (fm_lease){&ended, lease_end}; }
void fm_claim_make(fm_claim *out) { *out = (fm_claim){&ended, claim_drop}; }
int32_t fm_ended(void) { return ended; }

int32_t fm_renamer_drive(fm_renamer *renamer)
{
    const char *name = "old";
    if (renamer->rename(renamer, &name) != FM_OK) {
        return -1;
    }

    return (int32_t)strlen(name) * 10 + renamer->limit(renamer);
}

struct fm_cmd { int32_t id; };
static fm_cmd main_cmd = {9};

fm_cmd *fm_cmd_new(int32_t id)
{
    fm_cmd *cmd = malloc(sizeof *cmd);
    cmd->id = id;
    return cmd;
}

static int32_t cmd_ended;

void fm_cmd_free(fm_cmd *cmd)
{
    cmd_ended++;
    free(cmd);
}

int32_t fm_cmd_ended(void) { return cmd_ended; }

int32_t fm_cmd_id(const fm_cmd *cmd) { return cmd->id; }

const fm_cmd *fm_cmd_main(void) { return &main_cmd; }

int32_t fm_cmd_sum(fm_cmd *const *cmds, int32_t count)
{
    int32_t sum = 0;
    for (int32_t i = 0; i < count; i++) {
        sum = sum * 10 + cmds[i]->id;
    }

    return sum;
}

int32_t fm_batch_sum(const fm_batch *batch) { return batch->head->id * 100 + fm_cmd_sum(batch->items, batch->count); }

void fm_cmd_each(fm_cb_cmd fn, void *user) { fn(user, &main_cmd); }

static fm_status queue_current(fm_queue *self, fm_cmd **out_cmd)
{
    (void)self;
    *out_cmd = &main_cmd;
    return FM_OK;
}

static int32_t queue_submit(fm_queue *self, fm_cmd *const *cmds, int32_t count)
{
    (void)self;
    return fm_cmd_sum(cmds, count);
}

static fm_queue queue_table = {queue_current, queue_submit};

fm_queue *fm_queue_new(void) { return &queue_table; }

int32_t fm_queue_drive(fm_queue *queue)
{
    fm_cmd *cmd = NULL;
    if (queue->current(queue, &cmd) != FM_OK) {
        return -1;
    }

    fm_cmd *both[2] = {cmd, cmd};
    return queue->submit(queue, both, 2);
}

static fm_cb_seq kept_fn;
static void *kept_user;

static fm_status keeper_keep(fm_keeper *self, fm_cb_seq fn, void *user, int32_t accept)
{
    (void)self;
    if (!accept) {
        return FM_BAD;
    }

    kept_fn = fn;
    kept_user = user;
    return FM_OK;
}

static void keeper_fire(fm_keeper *self)
{
    (void)self;
    unsigned char byte = 7;
    kept_fn(kept_user, &byte, 1);
}

static fm_keeper keeper_table = {keeper_keep, keeper_fire, NULL};

fm_keeper *fm_keeper_new(void) { return &keeper_table; }

int32_t fm_pass_run(const fm_pass_desc *pass) { return pass->record == NULL ? 5 : pass->record(pass->user, 1); }

void fm_palette_fill(fm_palette *out)
{
    *out = (fm_palette){{FM_MOOD_WILD, FM_MOOD_CALM, FM_MOOD_WILD}, 3, {{1, 2}, {3, 4}}, 2};
}

int32_t fm_palette_sum(const fm_palette *palette)
{
    int32_t sum = (int32_t)palette->mood_count * 1000 + palette->pair_count * 100;
    for (uint32_t i = 0; i < palette->mood_count; i++) {
        sum += palette->moods[i] == FM_MOOD_WILD ? 10 : 0;
    }

    for (int32_t i = 0; i < palette->pair_count; i++) {
        sum += palette->pairs[i].left;
    }

    return sum;
}

static int32_t note_value = 7;
static int32_t notes_dropped;
static fm_note the_note = {&note_value};
static void note_destroy(fm_note *self) { notes_dropped += *(int32_t *)self->handle; }
void fm_note_make(fm_note_handle *out) { *out = (fm_note_handle){&the_note, note_destroy}; }
int32_t fm_note_dropped(void) { return notes_dropped; }

int32_t fm_notes_sum(fm_note *const *notes, uint32_t note_count)
{
    int32_t sum = 0;
    for (uint32_t i = 0; i < note_count; i++) {
        sum += *(int32_t *)notes[i]->handle;
    }

    return sum;
}

int32_t fm_binder_drive(fm_binder *binder)
{
    fm_note *const notes[2] = {&the_note, &the_note};
    return binder->bind(binder, notes, 2);
}

int32_t fm_names_length(const char **names, int32_t count)
{
    int32_t length = 0;
    for (int32_t i = 0; i < count; i++) {
        length += (int32_t)strlen(names[i]);
    }

    return length;
}

int32_t fm_roster_length(const fm_roster *roster) { return fm_names_length(roster->names, roster->count); }

int32_t fm_stepper_drive(fm_stepper *stepper)
{
    return stepper->step(stepper, 0) * 100 + stepper->step(stepper, 1) * 10 + stepper->step(stepper, 2);
}

static fm_vec vecs[2] = {{1, 2}, {3, 4}};

fm_status fm_vec_find(int32_t key, fm_vec **out_found)
{
    if (key < 0 || key > 1) {
        *out_found = NULL;
        return FM_BAD;
    }

    *out_found = &vecs[key];
    return FM_OK;
}

fm_status fm_vec_seek(int32_t key, const fm_vec **out_found)
{
    if (key < 0) {
        *out_found = &vecs[0];
        return FM_BAD;
    }

    *out_found = key > 1 ? NULL : &vecs[key];
    return FM_OK;
}

void fm_vec_first(fm_vec **out_found) { *out_found = &vecs[0]; }

fm_status fm_vec_lost(fm_vec **out_found)
{
    *out_found = NULL;
    return FM_OK;
}

int32_t fm_vec_total(void) { return vecs[0].x + vecs[0].y + vecs[1].x + vecs[1].y; }

int32_t fm_vec_lose_requested(void) { return getenv("FM_LOSE") != NULL; }

static fm_status finder_find(fm_finder *self, int32_t key, fm_vec **found)
{
    (void)self;
    return fm_vec_find(key, found);
}

static fm_status finder_maybe(fm_finder *self, int32_t key, const fm_vec **found)
{
    (void)self;
    const fm_vec *ignored = NULL;
    return fm_vec_seek(key, found == NULL ? &ignored : found);
}

fm_finder *fm_finder_new(void)
{
    static fm_finder finder = {finder_find, finder_maybe};
    return &finder;
}

int32_t fm_finder_drive(fm_finder *finder)
{
    fm_vec *found = NULL;
    if (finder->find(finder, 1, &found) != FM_OK || found != &vecs[1]) {
        return 1;
    }

    found = &vecs[0];
    if (finder->find(finder, -1, &found) == FM_OK || found != NULL) {
        return 2;
    }

    const fm_vec *seen = &vecs[0];
    if (finder->maybe(finder, 5, &seen) != FM_OK || seen != NULL) {
        return 3;
    }

    if (finder->maybe(finder, 1, &seen) != FM_OK || seen != &vecs[1]) {
        return 4;
    }

    return finder->maybe(finder, 1, NULL) == FM_OK ? 0 : 5;
}

int32_t fm_vec_locate(fm_cb_locate fn, void *user)
{
    fm_vec *found = &vecs[0];
    if (fn(user, &found) == FM_OK) {
        return found == NULL ? -1 : found->x;
    }

    return found == NULL ? 0 : -2;
}

fm_status fm_vec_both(fm_vec **out_first, const fm_vec **out_second)
{
    *out_first = &vecs[0];
    *out_second = &vecs[1];
    return FM_OK;
}

int32_t fm_vec_count(fm_vec **out_found)
{
    *out_found = &vecs[1];
    return 2;
}

fm_probe fm_vec_probe(int32_t key, fm_vec **out_found)
{
    *out_found = key == 0 ? &vecs[0] : NULL;
    return key == 0 ? FM_PROBE_HIT : key == 1 ? FM_PROBE_MISS : FM_PROBE_BAD;
}

static fm_status pool_both(fm_pool *self, fm_vec **first, const fm_vec **second)
{
    (void)self;
    return fm_vec_both(first, second);
}

static int32_t pool_count(fm_pool *self, fm_vec **found)
{
    (void)self;
    return fm_vec_count(found);
}

static fm_probe pool_probe(fm_pool *self, int32_t key, fm_vec **found)
{
    (void)self;
    return fm_vec_probe(key, found);
}

fm_pool *fm_pool_new(void)
{
    static fm_pool pool = {pool_both, pool_count, pool_probe};
    return &pool;
}

int32_t fm_pool_drive(fm_pool *pool)
{
    fm_vec *first = NULL;
    const fm_vec *second = NULL;
    if (pool->both(pool, &first, &second) != FM_OK || first != &vecs[0] || second != &vecs[1]) {
        return 1;
    }

    fm_vec *found = NULL;
    if (pool->count(pool, &found) != 2 || found != &vecs[1]) {
        return 2;
    }

    if (pool->probe(pool, 0, &found) != FM_PROBE_HIT || found != &vecs[0]) {
        return 3;
    }

    if (pool->probe(pool, 1, &found) != FM_PROBE_MISS || found != NULL) {
        return 4;
    }

    found = &vecs[0];
    return pool->probe(pool, 2, &found) == FM_PROBE_BAD && found == NULL ? 0 : 5;
}

int32_t fm_vec_gather(fm_cb_gather fn, void *user)
{
    fm_vec *first = &vecs[1];
    const fm_vec *second = &vecs[1];
    if (fn(user, &first, &second) == FM_OK) {
        return first->x * 10 + (second == NULL ? 0 : second->x);
    }

    return first == NULL && second == NULL ? 0 : -1;
}

int32_t fm_vec_tally(fm_cb_tally fn, void *user)
{
    fm_vec *found = NULL;
    int32_t count = fn(user, &found);
    return found == NULL ? -1 : count * 10 + found->x;
}

int32_t fm_vec_scout(fm_cb_scout fn, void *user)
{
    fm_vec *found = &vecs[1];
    fm_probe probe = fn(user, &found);
    return (int32_t)probe * 10 + (found == NULL ? 0 : found->x);
}

static int32_t shelf_value(fm_tab *self, int32_t add) { return self->base + add; }

static fm_tab shelf_tabs[2] = {{40, shelf_value}, {70, shelf_value}};

int32_t fm_tabs_each(fm_cb_tabs fn, void *user)
{
    fm_tab *tabs[2] = {&shelf_tabs[0], &shelf_tabs[1]};
    int32_t seen = fn(user, tabs, 2);
    return fn(user, NULL, 2) == 0 ? seen : -1;
}

int32_t fm_cmd_take(fm_cb_make fn, void *user)
{
    fm_cmd untouched = {0};
    fm_cmd *cmd = &untouched;
    if (fn(user, &cmd) != FM_OK) {
        return cmd == NULL ? -1 : -2;
    }

    int32_t id = fm_cmd_id(cmd);
    fm_cmd_free(cmd);
    return id;
}

int32_t fm_cmd_offer(fm_cb_offer fn, void *user)
{
    return fn(user, NULL) == FM_OK ? 0 : 1;
}

int32_t fm_minter_drive(fm_minter *minter, int32_t id)
{
    fm_cmd untouched = {0};
    fm_cmd *first = &untouched;
    fm_cmd *second = &untouched;
    if (minter->mint(minter, id, &first, &second) != FM_OK) {
        return first == NULL && second == NULL ? -1 : -2;
    }

    int32_t sum = fm_cmd_id(first) * 10 + fm_cmd_id(second);
    fm_cmd_free(first);
    fm_cmd_free(second);
    return sum;
}

int32_t fm_minter_unasked(fm_minter *minter, int32_t id)
{
    fm_cmd *first = NULL;
    if (minter->mint(minter, id, &first, NULL) != FM_OK || minter->take(minter, id, NULL) != FM_OK) {
        return -1;
    }

    int32_t given = fm_cmd_id(first);
    fm_cmd_free(first);
    return given;
}

static int32_t feeder_take(fm_feeder *self, fm_cb_make fn, void *user)
{
    (void)self;
    return fm_cmd_take(fn, user);
}

static int32_t feeder_tabs(fm_feeder *self, fm_cb_tabs fn, void *user)
{
    (void)self;
    return fm_tabs_each(fn, user);
}

fm_feeder *fm_feeder_new(void)
{
    static fm_feeder feeder = {feeder_tabs, feeder_take};
    return &feeder;
}

int32_t fm_names_each(fm_cb_names fn, void *user)
{
    const char *const names[3] = {"ab", "cde", NULL};
    int32_t seen = fn(user, names, 3);
    return fn(user, NULL, 3) == 0 ? seen : -1;
}

int32_t fm_labels_each(fm_cb_labels fn, void *user)
{
    char four[] = "four";
    char x[] = "x";
    char *names[2] = {four, x};
    int32_t seen = fn(user, names, 2);
    return fn(user, NULL, 2) == 0 ? seen : -1;
}

int32_t fm_tab_visit(fm_cb_object fn, void *user)
{
    return fn(user, &shelf_tabs[1], 5);
}

int32_t fm_tab_peek(fm_cb_peek fn, void *user)
{
    int32_t absent = fn(user, NULL);
    return absent * 1000 + fn(user, &shelf_tabs[0]);
}
