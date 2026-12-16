#include <chrono>
#include <cstdio>
#include <cstdlib>
#include <cstring>
#include <fcntl.h>
#include <io.h>
#include <vector>

#include "rgbcx.h"
#define ICBC_IMPLEMENTATION
#define ICBC_SIMD ICBC_SSE2
#include "icbc.h"
#define STB_DXT_IMPLEMENTATION
#include "stb_dxt.h"

using Byte = unsigned char;
using Clock = std::chrono::steady_clock;

static void encode(const Byte* rgba, int width, bool alpha, int mode, Byte* out) {
    const float weights[16] = {1,1,1,1, 1,1,1,1, 1,1,1,1, 1,1,1,1};
    const float rgb[3] = {1,1,1};
    for (int y = 0; y < width; y += 4) {
        for (int x = 0; x < width; x += 4) {
            alignas(16) Byte tile[64];
            for (int row = 0; row < 4; ++row)
                std::memcpy(tile + row * 16, rgba + ((y + row) * width + x) * 4, 16);
            if (mode <= 1) {
                stb_compress_dxt_block(out, tile, alpha, mode ? STB_DXT_HIGHQUAL : STB_DXT_NORMAL);
            } else if (mode <= 4) {
                const int level = mode == 2 ? 4 : mode == 3 ? 10 : 18;
                if (alpha)
                    rgbcx::encode_bc3_hq(level, out, tile);
                else
                    rgbcx::encode_bc1(level, out, tile, true, false);
            } else {
                alignas(16) float pixels[64];
                for (int j = 0; j < 64; ++j) pixels[j] = tile[j] * (1.0f / 255.0f);
                // Use BC4 for alpha. Disable three-color mode even on opaque images to avoid transparent black during refinement.
                if (alpha) rgbcx::encode_bc4_hq(out, tile + 3, 4);
                icbc::compress_bc1(mode == 5 ? icbc::Quality_Default : icbc::Quality_Max,
                    pixels, weights, rgb, false, false, out + (alpha ? 8 : 0));
            }
            out += alpha ? 16 : 8;
        }
    }
}

int main(int argc, char** argv) {
    if (argc != 4) return 2;
    const int width = std::atoi(argv[1]), start = std::atoi(argv[3]);
    if (width != 2048 || start < 0 || start >= 7) return 2;
    const bool alpha = std::atoi(argv[2]) != 0;
    _setmode(_fileno(stdin), _O_BINARY);
    _setmode(_fileno(stdout), _O_BINARY);
    std::vector<Byte> pixels(width * width * 4), blocks(width * width / (alpha ? 1 : 2));
    if (std::fread(pixels.data(), 1, pixels.size(), stdin) != pixels.size()) return 3;
    rgbcx::init();
    icbc::init();
    for (int i = 0; i < 7; ++i) {
        const int mode = (i + start) % 7;
        const auto t = Clock::now();
        encode(pixels.data(), width, alpha, mode, blocks.data());
        const double ms = std::chrono::duration<double, std::milli>(Clock::now() - t).count();
        if (std::fwrite(&ms, sizeof(ms), 1, stdout) != 1 ||
            std::fwrite(blocks.data(), 1, blocks.size(), stdout) != blocks.size()) return 4;
    }
    return 0;
}
