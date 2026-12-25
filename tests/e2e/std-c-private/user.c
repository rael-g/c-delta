#include <stddef.h>
#include <stdint.h>

void a_sha256(const uint8_t *data, size_t length, uint8_t *digest);
void b_sha256(const uint8_t *data, size_t length, uint8_t *digest);

void user_sha256(const uint8_t *data, size_t length, uint8_t *first, uint8_t *second)
{
    a_sha256(data, length, first);
    b_sha256(data, length, second);
}
