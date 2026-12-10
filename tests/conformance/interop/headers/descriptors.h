#ifndef DESCRIPTORS_H
#define DESCRIPTORS_H

typedef struct ds_entry
{
    int id;
    float weight;
} ds_entry;

static const ds_entry ds_entries[3] = { { 3, 0.5f }, { 7, 1.5f }, { 11, 2.5f } };
static const int ds_primes[4] = { 2, 3, 5, 7 };

#define DS_ENTRY_COUNT (sizeof(ds_entries) / sizeof(ds_entries[0]))

#endif
