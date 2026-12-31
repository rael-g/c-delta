cmake_minimum_required(VERSION 3.20)
project(codec C)

add_library(codec src/codec.c)
target_include_directories(codec PUBLIC $<BUILD_INTERFACE:${CMAKE_CURRENT_SOURCE_DIR}/include> $<INSTALL_INTERFACE:include>)

install(TARGETS codec ARCHIVE DESTINATION lib LIBRARY DESTINATION lib RUNTIME DESTINATION bin)
install(FILES include/codec.h DESTINATION include)
