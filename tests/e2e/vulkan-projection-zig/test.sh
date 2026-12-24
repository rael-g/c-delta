source ../projection-zig.sh

copy_project vulkan-headers-projection
project_zig
run_suite -lc -lvulkan
