typedef enum fl_mood { FL_CALM, FL_WILD } fl_mood;
typedef struct fl_pair { int left; int right; } fl_pair;
typedef struct fl_key fl_key;
typedef struct fl_grid { fl_mood moods[3]; fl_pair pairs[2]; fl_key *keys[2]; } fl_grid;
typedef struct fl_wrapped { fl_grid grids[2]; } fl_wrapped;
typedef struct fl_raw { int *items[2]; } fl_raw;
typedef struct fl_bits { int bit : 1; } fl_bits;
typedef struct fl_holds_bits { fl_bits bits[2]; } fl_holds_bits;

void fl_use(const fl_wrapped *wrapped, const fl_raw *raw, const fl_holds_bits *held);
