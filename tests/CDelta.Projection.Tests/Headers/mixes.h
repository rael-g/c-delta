int mix(float weight, int count);
int mix_trailing(int count, float weight);
int mix_counted(float weight, const int* items, int count);

typedef struct mix_view {
    int (*scale)(struct mix_view* self, float factor, int count);
} mix_view;
