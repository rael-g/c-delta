enum unnamed_state { UNNAMED_OK, UNNAMED_MORE, UNNAMED_FAIL };

int unnamed_call(void*, int (*cb)(void*), void*);
