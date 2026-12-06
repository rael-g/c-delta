typedef struct note note;

enum note_status { NOTE_OK = 0, NOTE_FULL = 1, NOTE_BAD = 2 };

/**
 * Opens a note.
 * @param[out] result receives the note
 * @ann result: owned(release: note_close)
 */
int note_open(const char* path, note** result);

/** Closes a note. */
void note_close(note* value);

/**
 * Edits a note.
 * @param[in,out] size capacity on entry, count on return
 * @ann status(type: note_status, success: zero)
 * @ann buffer: sequence(count: size)
 */
int note_edit(char* buffer, unsigned long* size);

/** A note header. */
struct note_header {
    /** @ann sequence(count: length) */
    const char* name;
    unsigned long length;
    /** @ann hidden */
    int state;
};

/** The state of an edit.
 * @ann status(type: note_status, success: zero)
 */
enum edit_state { EDIT_DONE, EDIT_MORE };
