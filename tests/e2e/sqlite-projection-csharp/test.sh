source ../projection-csharp.sh

copy_project sqlite-projection
system_headers sqlite3.h
project_csharp -p:SuiteHeaders="$work/headers"
run_suite
