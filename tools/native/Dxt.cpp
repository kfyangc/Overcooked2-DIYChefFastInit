#include "rgbcx.h"
#include <algorithm>
#include <cstring>

using Pixel = unsigned char;
#define API extern "C" __declspec(dllexport)

API int IsOpaque(const Pixel* rgba, int length) {
    for (int i = 3; i < length; i += 4)
        if (rgba[i] != 255) return 0;
    return 1;
}

// Each level is reduced from uncompressed pixels. Reuse the consumed input
// as scratch so a 32-bit process never needs a second RGBA surface.
API int EncodeDxt(Pixel* rgba, int w, int h, Pixel* target, int capacity, int block) {
    static const bool initialized = [] { rgbcx::init(); return true; }();
    (void)initialized;
    if (w < 4 || h < 4 || w > 2048 || h > 2048 || (block != 8 && block != 16)) return 0;
    int used = 0;
    for (;;) {
        for (int y = 0; y < h; y += 4) {
            for (int x = 0; x < w; x += 4) {
                if (capacity - used < block) return 0;
                alignas(16) Pixel tile[64];
                for (int j = 0; j < 4; ++j) {
                    auto row = rgba + 4 * (std::min(y+j, h-1)*w + x);
                    if (x + 4 <= w) std::memcpy(tile + j*16, row, 16);
                    else for (int k = 0; k < 4; ++k)
                        std::memcpy(tile + j*16 + k*4, row + 4*std::min(k, w-x-1), 4);
                }
                if (block == 16) rgbcx::encode_bc3_hq(4, target + used, tile);
                else rgbcx::encode_bc1(4, target + used, tile, true, false);
                used += block;
            }
        }
        if (w == 1 && h == 1) return used;
        int nextW = std::max(1, w/2), nextH = std::max(1, h/2);
        int dx = w == 1 ? 0 : 4, dy = h == 1 ? 0 : w*4;
        Pixel* dst = rgba;
        for (int y = 0; y < nextH; ++y) {
            for (int x = 0; x < nextW; ++x) {
                auto p = rgba + 8*(y*w+x);
                // Rectangular chains can reach odd sizes. Include the trailing
                // row/column in the last footprint instead of losing its alpha.
                if ((w > 1 && (w & 1) && x == nextW-1) || (h > 1 && (h & 1) && y == nextH-1)) {
                    int cols = std::min(3, w-2*x), rows = std::min(3, h-2*y);
                    if (x < nextW-1) cols = 2;
                    if (y < nextH-1) rows = 2;
                    int count = rows * cols;
                    for (int c = 0; c < 4; ++c) {
                        int sum = 0;
                        for (int j = 0; j < rows; ++j)
                            for (int i = 0; i < cols; ++i) sum += p[c + 4*(j*w+i)];
                        *dst++ = Pixel((sum + count/2)/count);
                    }
                    continue;
                }
                for (int c = 0; c < 4; ++c)
                    *dst++ = Pixel((p[c]+p[c+dx]+p[c+dy]+p[c+dx+dy]+2)/4);
            }
        }
        w = nextW;
        h = nextH;
    }
}
