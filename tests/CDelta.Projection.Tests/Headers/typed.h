typedef struct typed_reg {
    int count;
    void* (*find)(struct typed_reg* self, int id);
    void (*store)(struct typed_reg* self, int id, const void* value);
} typed_reg;

void* typed_find(int id);
void* typed_must(int id);
void typed_put(int id, const void* value);
void typed_fill(int id, void* value);
void* typed_plain(int id);
int typed_count(const typed_reg* reg);
