cmake_minimum_required(VERSION 3.20)
project(toolchain_probe C)

add_library(answer STATIC lib/answer.c)
target_include_directories(answer PUBLIC lib)

add_executable(app main.c)
target_link_libraries(app PRIVATE answer)
