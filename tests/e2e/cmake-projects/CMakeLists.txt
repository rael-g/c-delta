cmake_minimum_required(VERSION 3.15)
project(app C)

if(NOT CDelta_DIR)
  message(FATAL_ERROR "CDelta_DIR must be the output of cdc cmake")
endif()

find_package(CDelta REQUIRED)
cdelta_add_library(parser parser/Parser.csproj ${PARSER_KIND})
add_executable(app app/main.c)
target_link_libraries(app PRIVATE parser)
