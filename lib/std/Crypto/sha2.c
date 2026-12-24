#include "bearssl_hash.h"

void cdelta_std_sha256(const void *source, size_t length, void *destination)
{
    br_sha256_context context;
    br_sha256_init(&context);
    br_sha256_update(&context, source, length);
    br_sha256_out(&context, destination);
}

void cdelta_std_sha384(const void *source, size_t length, void *destination)
{
    br_sha384_context context;
    br_sha384_init(&context);
    br_sha384_update(&context, source, length);
    br_sha384_out(&context, destination);
}

void cdelta_std_sha512(const void *source, size_t length, void *destination)
{
    br_sha512_context context;
    br_sha512_init(&context);
    br_sha512_update(&context, source, length);
    br_sha512_out(&context, destination);
}
