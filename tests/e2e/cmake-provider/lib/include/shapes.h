int shapes_scale(void);
int shapes_level(void);
int generated_value(void);
int shapes_secret(void);

#ifdef SHAPES_SECRET
#define SHAPES_SEES_SECRET 1
#else
#define SHAPES_SEES_SECRET 0
#endif
