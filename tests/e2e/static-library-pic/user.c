int table_add(int *data, int index);

int user_add(void)
{
    int data[4] = {1, 2, 3, 4};
    table_add(data, 1);
    return table_add(data, 2);
}
