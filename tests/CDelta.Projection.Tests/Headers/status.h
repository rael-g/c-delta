enum near_status { NEAR_OK = 0, NEAR_FAILED = 1, NEAR_DONE = 5 };
enum far_status { FAR_OK = 0, FAR_FAILED = 1, FAR_BELOW = -1, FAR_LIMIT = 2147483647 };
enum near_status near_call(int value);
enum far_status far_call(int value);
