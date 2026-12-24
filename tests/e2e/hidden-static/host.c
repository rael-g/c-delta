int plugin_run(int value);

int main(void) { return plugin_run(10) == 16 ? 0 : 1; }
