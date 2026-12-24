#ifndef DEVICE_H
#define DEVICE_H

typedef struct CDevice
{
    int (*open)(struct CDevice* self, int size);
    void (*close)(struct CDevice* self, int handle);
    int (*total)(void);
    int (*fetch)(int handle, int* info);
    int version;
} CDevice;

typedef struct CHandle CHandle;

#endif
