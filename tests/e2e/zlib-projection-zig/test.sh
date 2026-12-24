source ../projection-zig.sh

copy_project zlib-projection
project_zig
run_suite -lc -lz
