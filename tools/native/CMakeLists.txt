cmake_minimum_required(VERSION 3.18)
project(ChefCodec LANGUAGES CXX)
if(NOT MSVC OR NOT CMAKE_SIZEOF_VOID_P EQUAL 4)
    message(FATAL_ERROR "ChefCodec requires MSVC Win32")
endif()
set(LIB "${CMAKE_CURRENT_SOURCE_DIR}/../../lib")
add_library(ChefCodec SHARED ChefCodec.cpp Dxt.cpp "${LIB}/rgbcx/rgbcx.cpp")
target_include_directories(ChefCodec PRIVATE "${LIB}/rgbcx")
target_include_directories(ChefCodec PRIVATE "${LIB}/libwebp-1.6.0/src" "${LIB}/zstd-1.5.7/lib")
set_property(TARGET ChefCodec PROPERTY MSVC_RUNTIME_LIBRARY MultiThreaded)
target_link_libraries(ChefCodec PRIVATE "${LIB}/build-webp/Release/libwebp.lib"
    "${LIB}/build-webp/Release/libsharpyuv.lib" "${LIB}/build-zstd/lib/Release/zstd_static.lib"
    windowscodecs ole32)
