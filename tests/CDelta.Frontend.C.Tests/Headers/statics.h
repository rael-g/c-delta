struct entry { int id; };

static const int retries = 3;
static const double scale = 0.5;
static const struct entry entries[2] = { { 3 }, { 7 } };
static const char *const label = "label";
static int counter = 0;
extern const int shared;
