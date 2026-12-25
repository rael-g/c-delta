typedef void (*job_body)(int item, void* user);
typedef void (*job_done)(int state, void* user);

void job_submit(job_done done, void* user);
void job_each(job_body body, job_done done, void* user);
void job_again(job_body body, job_done done, void* user);
void job_third(job_body body, job_done done, void* user);
