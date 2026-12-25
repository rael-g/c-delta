struct pt_vec { float x; float y; };
struct pt_vec* pt_origin(void);
const struct pt_vec* pt_unit(void);
struct pt_vec* pt_find(int key);

typedef struct pt_shelf pt_shelf;
struct pt_shelf {
    struct pt_vec* (*at)(pt_shelf* self, int key);
    const struct pt_vec* (*head)(pt_shelf* self);
    int (*weigh)(pt_shelf* self, const struct pt_vec* vec);
};
pt_shelf* pt_shelf_open(void);
int pt_weigh(const struct pt_vec* vec);
