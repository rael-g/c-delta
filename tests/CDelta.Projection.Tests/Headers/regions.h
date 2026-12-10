typedef struct region_box { int x; int y; } region_box;

typedef struct region_node { int id; struct region_node* next; } region_node;

int region_area(const region_box* box);
int region_area_or_unit(const region_box* box);
int region_keep(const region_box* box, int id);
int region_write(region_box* box);
int region_chain(const region_node* node);
void region_free(region_box* box);
