cmake_minimum_required(VERSION 3.20)
project(math C)

add_library(math STATIC src/math3d.c)
target_include_directories(math PUBLIC include)
