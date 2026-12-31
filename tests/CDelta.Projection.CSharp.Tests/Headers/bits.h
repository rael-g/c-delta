#include <stdbool.h>

enum tone { TONE_LOW, TONE_HIGH };

struct sizes { unsigned char tag : 3; unsigned int wide : 5; unsigned short half : 9; unsigned long long last : 33; };

struct after { char lead; int rest : 5; };

struct before { int head : 20; char tail; };

struct tones { enum tone tone : 2; bool set : 1; unsigned short level : 12; };

struct __attribute__((packed)) crowded { unsigned char low : 5; unsigned long long high : 60; };

struct __attribute__((packed)) small { unsigned int value : 20; };

struct gaps { char first; int : 0; char second; int low : 3; int : 0; int high : 3; };

struct spaced { char first; int : 0; char second; };

struct signs { int below : 5; unsigned int above : 5; };

struct unsigns { unsigned short above : 4; short below : 4; };

struct holder { char mark; struct sizes sizes; struct after after; struct before before; struct tones tones; struct crowded crowded; struct small small; struct gaps gaps; struct spaced spaced; struct signs signs; struct unsigns unsigns; char end; };

int size_of_holder(void);
void fill(struct holder* holder);
int matches(const struct holder* holder);
struct holder echo(struct holder holder);
struct sizes same_sizes(struct sizes sizes);
