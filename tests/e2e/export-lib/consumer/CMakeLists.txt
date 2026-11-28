cmake_minimum_required(VERSION 3.15)
project(consumer C)

find_package(geometry 1 REQUIRED)
add_executable(consumer ../consumer.c)
target_link_libraries(consumer PRIVATE geometry::geometry)
