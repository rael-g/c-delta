source ../projection-csharp.sh

copy_project vulkan-headers-projection
system_headers vulkan vk_video
project_csharp -p:SuiteHeaders="$work/headers"
run_suite
