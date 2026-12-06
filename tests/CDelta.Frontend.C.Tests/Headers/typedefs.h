enum level { LEVEL_LOW, LEVEL_HIGH };

/** @ann bool */
typedef unsigned int flag_bool;

typedef unsigned int flag_bits;

/** @ann enum(type: level) */
typedef int level_value;

struct config {
    flag_bool enabled;
    level_value level;
    flag_bits bits;
};

flag_bool config_check(const struct config* value, level_value level, flag_bits bits);

/**
 * @ann priority: default(value: LEVEL_HIGH)
 * @ann handle: kept(release: config_release, key: handle)
 * @ann state: context(callback: handler, index: 0, scope: kept)
 */
void config_watch(void* handle, void* state, void (*handler)(void*), int priority);

void config_release(void* handle);
