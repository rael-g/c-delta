typedef struct { int x; int y; } cell;

struct grid { cell cells[3]; unsigned char tag[4]; float weights[2]; double scale; };

int grid_total(const struct grid* grid);
