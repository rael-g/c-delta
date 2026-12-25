#include <stddef.h>
#include <stdint.h>
#include <stdio.h>

void a_sha256(const uint8_t *data, size_t length, uint8_t *digest);
void b_sha256(const uint8_t *data, size_t length, uint8_t *digest);

static void print(const uint8_t *digest)
{
    for (int i = 0; i < 32; i++)
    {
        printf("%02x", digest[i]);
    }

    printf("\n");
}

int main(void)
{
    uint8_t digest[32];
    a_sha256((const uint8_t *)"abc", 3, digest);
    print(digest);
    b_sha256((const uint8_t *)"abc", 3, digest);
    print(digest);
    return 0;
}
