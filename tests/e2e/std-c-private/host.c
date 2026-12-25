#include <stddef.h>
#include <stdint.h>
#include <string.h>

void user_sha256(const uint8_t *data, size_t length, uint8_t *first, uint8_t *second);

int main(void)
{
    uint8_t first[32];
    uint8_t second[32];
    user_sha256((const uint8_t *)"abc", 3, first, second);
    return memcmp(first, second, sizeof first) != 0 || first[0] != 0xba || first[31] != 0xad;
}
