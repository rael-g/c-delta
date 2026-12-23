source ../projection-zig.sh

copy_project sqlite-projection
system_headers sqlite3.h
project_zig -p:SuiteHeaders="$work/headers"
run_suite -lc -lsqlite3
