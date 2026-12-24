source ../projection-zig.sh

copy_project sqlite-projection
project_zig
run_suite -lc -lsqlite3
