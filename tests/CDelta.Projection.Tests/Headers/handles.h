#pragma once
typedef struct hd_key hd_key;
typedef struct hd_box hd_box;
typedef void (*hd_cb)(void *user, hd_key *key);
hd_key *hd_key_main(void);
int hd_key_id(const hd_key *key);
void hd_key_drop(hd_key *key);
void hd_each(hd_cb fn, void *user);
hd_box *hd_box_new(void);
hd_box *hd_box_peek(void);
void hd_box_free(hd_box *box);
int hd_count(hd_key *const *keys, int count);
