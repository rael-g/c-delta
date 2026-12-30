typedef struct ke_x ke_x;

/// A table.
/// @ann table(self: self)
struct ke_x
{
    void (*run)(ke_x *self);
};

/// A forward declaration documented alone.
/// @ann table(self: self)
struct ke_y;

typedef struct ke_y ke_y;

struct ke_y
{
    void (*run)(ke_y *self);
};
