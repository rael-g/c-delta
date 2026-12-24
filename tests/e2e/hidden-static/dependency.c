int hidden_counter = 5;

int hidden_add(int value) { return value + hidden_counter; }

int __attribute__((visibility("default"))) hidden_marked(void) { return 1; }
