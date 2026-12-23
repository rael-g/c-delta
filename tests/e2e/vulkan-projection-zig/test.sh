source ../projection-zig.sh

copy_project vulkan-headers-projection
system_headers vulkan vk_video
project_zig -p:SuiteHeaders="$work/headers"
run_suite -lc -lvulkan
