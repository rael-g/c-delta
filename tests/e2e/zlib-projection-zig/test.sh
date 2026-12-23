source ../projection-zig.sh

copy_project zlib-projection
system_headers zlib.h zconf.h
project_zig -p:SuiteHeaders="$work/headers"
run_suite -lc -lz
