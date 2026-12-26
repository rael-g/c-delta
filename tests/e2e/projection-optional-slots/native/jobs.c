#include "jobs.h"

int job_drive(job_table* table)
{
    if (table->each != NULL || table->names != NULL || table->tags != NULL || table->drain != NULL || table->label != NULL)
    {
        return -1;
    }

    return table->weigh(table, 20) + table->last(table, 1);
}
