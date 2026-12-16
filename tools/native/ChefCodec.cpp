#define NOMINMAX
#include <windows.h>
#include <wincodec.h>
#include <wrl/client.h>
#include <algorithm>
#include <webp/encode.h>
#include <webp/decode.h>
#include <zstd.h>

using Microsoft::WRL::ComPtr;
#define API extern "C" __declspec(dllexport)
constexpr UINT MaxEdge = 2048;

struct Apartment {
    HRESULT status = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    ~Apartment() { if (SUCCEEDED(status)) CoUninitialize(); }
};

// Decode only local PNGs. WIC scales before copying the bounded RGBA surface.
API int ReadPng(const wchar_t* path, BYTE* pixels, int capacity, int* width, int* height) {
    Apartment com;
    if (FAILED(com.status) && com.status != RPC_E_CHANGED_MODE) return 0;
    ComPtr<IWICImagingFactory> factory;
    ComPtr<IWICBitmapDecoder> decoder;
    ComPtr<IWICBitmapFrameDecode> frame;
    ComPtr<IWICBitmapScaler> scaler;
    ComPtr<IWICFormatConverter> converter;
    UINT w, h;
    GUID container;
    if (FAILED(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&factory))) ||
        FAILED(factory->CreateDecoderFromFilename(path, nullptr, GENERIC_READ, WICDecodeMetadataCacheOnDemand, &decoder)) ||
        FAILED(decoder->GetContainerFormat(&container)) || container != GUID_ContainerFormatPng ||
        FAILED(decoder->GetFrame(0, &frame)) || FAILED(frame->GetSize(&w, &h)) ||
        !w || !h || w > 8192 || h > 8192 || w*h > 16777216) return 0;
    IWICBitmapSource* input = frame.Get();
    UINT edge = std::max(w, h);
    if (edge > MaxEdge) {
        w = std::max(1u, (w*MaxEdge + edge/2)/edge);
        h = std::max(1u, (h*MaxEdge + edge/2)/edge);
        if (FAILED(factory->CreateBitmapScaler(&scaler)) ||
            FAILED(scaler->Initialize(input, w, h, WICBitmapInterpolationModeFant))) return 0;
        input = scaler.Get();
    }
    if (capacity < int(w*h*4) || FAILED(factory->CreateFormatConverter(&converter)) ||
        FAILED(converter->Initialize(input, GUID_WICPixelFormat32bppRGBA, WICBitmapDitherTypeNone,
                                    nullptr, 0, WICBitmapPaletteTypeCustom)) ||
        FAILED(converter->CopyPixels(nullptr, w*4, capacity, pixels))) return 0;
    *width = int(w);
    *height = int(h);
    return 1;
}

API int EncodeWebP(const BYTE* pixels, int w, int h, BYTE** output) {
    if (w < 1 || h < 1 || w > int(MaxEdge) || h > int(MaxEdge)) return 0;
    return int(WebPEncodeRGBA(pixels, w, h, w*4, 95.0f, output));
}

API void FreeWebP(BYTE* data) { WebPFree(data); }

// Decode into caller-owned memory. Negative stride converts top-down WebP to Unity's bottom-up layout.
API int DecodeWebP(const BYTE* bytes, int length, BYTE* pixels, int w, int h) {
    WebPDecoderConfig config;
    if (length < 1 || w < 1 || h < 1 || w > int(MaxEdge) || h > int(MaxEdge) || !WebPInitDecoderConfig(&config) ||
        WebPGetFeatures(bytes, length, &config.input) != VP8_STATUS_OK ||
        config.input.width != w || config.input.height != h || config.input.has_animation) return 0;
    config.output.colorspace = MODE_RGBA;
    config.output.is_external_memory = 1;
    config.output.u.RGBA.rgba = pixels + (h-1)*w*4;
    config.output.u.RGBA.stride = -w*4;
    config.output.u.RGBA.size = w*h*4;
    return WebPDecode(bytes, length, &config) == VP8_STATUS_OK;
}

API int Pack(const BYTE* input, int length, BYTE* output, int capacity) {
    if (length <= 0 || capacity <= 0) return 0;
    size_t size = ZSTD_compress(output, capacity, input, length, 7);
    return ZSTD_isError(size) ? 0 : int(size);
}

API int Unpack(const BYTE* input, int length, BYTE* output, int capacity) {
    if (length <= 0 || capacity <= 0 || ZSTD_getFrameContentSize(input, length) != size_t(capacity) ||
        ZSTD_findFrameCompressedSize(input, length) != size_t(length)) return 0;
    return ZSTD_decompress(output, capacity, input, length) == size_t(capacity);
}
