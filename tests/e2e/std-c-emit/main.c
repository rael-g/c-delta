#include <stddef.h>
#include <stdint.h>

void a_sha256(const uint8_t *data, size_t length, uint8_t *digest);
void b_sha256(const uint8_t *data, size_t length, uint8_t *digest);

int main(void)
{
    uint8_t digest[32];
    a_sha256((const uint8_t *)"abc", 3, digest);
    if (digest[0] != 0xba || digest[31] != 0xad)
    {
        return 1;
    }

    b_sha256((const uint8_t *)"abc", 3, digest);
    return digest[0] != 0xba || digest[31] != 0xad;
}
