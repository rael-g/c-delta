source ../projection-csharp.sh

copy_project zlib-projection
system_headers zlib.h zconf.h
project_csharp -p:SuiteHeaders="$work/headers"
run_suite
