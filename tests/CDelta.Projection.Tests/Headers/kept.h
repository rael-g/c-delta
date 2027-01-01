typedef struct kept_hub kept_hub;
typedef void (*kept_hook)(int value, void* user);
typedef int (*kept_watch)(int value, void* user);

kept_hub* kept_hub_new(void);
void kept_hub_free(kept_hub* hub);
void kept_hub_on(kept_hub* hub, kept_hook hook, void* user);
kept_hub* kept_hub_open(kept_hook hook, void* user);
void kept_loose(kept_hook hook, void* user);
void kept_watch_set(int slot, kept_watch watch, void* user);
void kept_watch_clear(int slot);
void kept_unnamed(kept_watch watch, void* user);
void kept_once(kept_watch watch, void* user);
void kept_hub_watch(kept_hub* hub, kept_watch watch, void* user);
void kept_hub_unwatch(kept_hub* hub);
void kept_defer(kept_watch watch, void* user, int size);
void kept_log(kept_watch watch, void* user);
void kept_hub_log(kept_hub* hub, kept_hook hook, void* user);
kept_hub* kept_pair(kept_hook hook, void* user, kept_watch watch);
