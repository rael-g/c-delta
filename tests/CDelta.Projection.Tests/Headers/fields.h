typedef enum fl_mood { FL_CALM, FL_WILD } fl_mood;
typedef struct fl_pair { int left; int right; } fl_pair;
typedef struct fl_key fl_key;
typedef struct fl_grid { fl_mood moods[3]; fl_pair pairs[2]; fl_key *keys[2]; } fl_grid;
typedef struct fl_wrapped { fl_grid grids[2]; } fl_wrapped;
typedef struct fl_raw { int *items[2]; } fl_raw;
typedef struct fl_bits { int bit : 1; } fl_bits;
typedef struct fl_holds_bits { fl_bits bits[2]; } fl_holds_bits;

void fl_use(const fl_wrapped *wrapped, const fl_raw *raw, const fl_holds_bits *held);

typedef struct fl_links {
    const fl_pair *first;
    fl_pair *maybe;
    void *payload;
    void *window;
    void **cols;
    int col_count;
    const char *const *files;
    int file_count;
    fl_key *key;
} fl_links;
typedef struct fl_untyped { void *value; } fl_untyped;
typedef struct fl_endless { const fl_pair *pairs; } fl_endless;

typedef struct fl_cmd fl_cmd;
fl_cmd *fl_cmd_new(void);
void fl_cmd_free(fl_cmd *cmd);
const fl_cmd *fl_cmd_main(void);
int fl_cmd_sum(fl_cmd *const *cmds, int count);
int fl_cmd_take(fl_cmd **cmds, int count);
int fl_cmd_one(fl_cmd *cmd);

typedef struct fl_pix { int w; } fl_pix;
fl_pix *fl_pix_new(void);
void fl_pix_free(fl_pix *pix);
typedef struct fl_frame { fl_pix *pix; } fl_frame;

void fl_rename(const char **name);
typedef struct fl_ctx fl_ctx;
typedef struct fl_job { void *user; void (*run)(fl_ctx *ctx, void *user); } fl_job;
typedef struct fl_board { void (*post)(struct fl_board *self, const fl_job *job); } fl_board;

int fl_read(const fl_links *links, const fl_untyped *untyped, const fl_endless *endless, const fl_frame *frame);
