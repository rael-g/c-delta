cmake_minimum_required(VERSION 3.20)
project(demo C)

option(DEMO_EXTRA "Report the extra feature" OFF)

add_library(demo src/demo.c)
target_include_directories(demo PUBLIC $<BUILD_INTERFACE:${CMAKE_CURRENT_SOURCE_DIR}/include> $<INSTALL_INTERFACE:include>)
if(DEMO_EXTRA)
  target_compile_definitions(demo PRIVATE DEMO_EXTRA=1)
endif()

install(TARGETS demo ARCHIVE DESTINATION lib LIBRARY DESTINATION lib RUNTIME DESTINATION bin)
install(FILES include/demo.h DESTINATION include)

configure_file(demo.pc.in demo.pc @ONLY)
install(FILES ${CMAKE_CURRENT_BINARY_DIR}/demo.pc DESTINATION lib/pkgconfig)
