cmake_minimum_required(VERSION 3.20)
project(shapes C)

set(SHAPES_LEVEL 1 CACHE STRING "The level the library reports")

configure_file(config.h.in config.h)

add_library(shapes STATIC src/shapes.c)
target_compile_definitions(shapes PUBLIC SHAPES_SCALE=3)
target_compile_definitions(shapes PRIVATE SHAPES_SECRET=5)
target_include_directories(shapes PUBLIC include ${CMAKE_CURRENT_BINARY_DIR})

add_library(unused STATIC src/unused.c)

add_custom_command(
    OUTPUT ${CMAKE_CURRENT_BINARY_DIR}/generated.c
    COMMAND ${CMAKE_COMMAND} -DOUT=${CMAKE_CURRENT_BINARY_DIR}/generated.c -P ${CMAKE_CURRENT_SOURCE_DIR}/generate.cmake
    DEPENDS generate.cmake)
add_library(generated STATIC ${CMAKE_CURRENT_BINARY_DIR}/generated.c)
