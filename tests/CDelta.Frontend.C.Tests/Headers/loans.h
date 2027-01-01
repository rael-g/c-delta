typedef void (*loan_done)(void* user);

void loan_read(unsigned char* dst, loan_done done, void* user);
void loan_write(const unsigned char* src, loan_done done, void* user);
void loan_seek(unsigned char* dst, int count, loan_done done, void* user);
