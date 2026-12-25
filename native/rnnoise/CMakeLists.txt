cmake_minimum_required(VERSION 3.20)
project(rnnoise C)

set(CMAKE_C_STANDARD 99)
set(CMAKE_WINDOWS_EXPORT_ALL_SYMBOLS ON)

set(RNNOISE_SOURCES
    "${RNNOISE_SRC_DIR}/src/denoise.c"
    "${RNNOISE_SRC_DIR}/src/rnn.c"
    "${RNNOISE_SRC_DIR}/src/pitch.c"
    "${RNNOISE_SRC_DIR}/src/kiss_fft.c"
    "${RNNOISE_SRC_DIR}/src/celt_lpc.c"
    "${RNNOISE_SRC_DIR}/src/nnet.c"
    "${RNNOISE_SRC_DIR}/src/nnet_default.c"
    "${RNNOISE_SRC_DIR}/src/parse_lpcnet_weights.c"
    "${RNNOISE_SRC_DIR}/src/rnnoise_data.c"
    "${RNNOISE_SRC_DIR}/src/rnnoise_tables.c"
)

add_library(rnnoise SHARED ${RNNOISE_SOURCES})
target_include_directories(rnnoise PRIVATE
    "${RNNOISE_SRC_DIR}/include"
    "${RNNOISE_SRC_DIR}/src"
)
target_compile_definitions(rnnoise PRIVATE
    RNNOISE_BUILD
    DLL_EXPORT
    _USE_MATH_DEFINES
)
