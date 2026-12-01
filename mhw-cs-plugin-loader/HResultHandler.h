#pragma once
#include "Log.h"

#include <intsafe.h>

class HResultHandler {
public:
    static inline void Handle(HRESULT hr, const char* file, int line) {
        if (FAILED(hr)) {
            dlog::fatal_error("HRESULT failed: 0x{:X} at {}:{}", (unsigned long)hr, file, line);
        }
    }

    static inline void Handle(HRESULT hr, const char* file, int line, const char* msg) {
        if (FAILED(hr)) {
            dlog::fatal_error("HRESULT failed: 0x{:X} at {}:{}\nMessage: {}", (unsigned long)hr, file, line, msg);
        }
    }
};

#define HandleResult(hr, ...) HResultHandler::Handle(hr, __FILE__, __LINE__, __VA_ARGS__)
