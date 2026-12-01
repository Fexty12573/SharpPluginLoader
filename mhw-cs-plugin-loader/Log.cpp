#include "Log.h"
#include "Config.h"
#include "LoaderConfig.h"
#include "Preloader.h"

#include <chrono>
#include <fstream>
#include <filesystem>

namespace debug::log::impl {
static HANDLE s_console = nullptr;
static std::ofstream s_file;

static bool s_log_to_cmd = true;
static loader::LogLevel s_console_log_level = loader::INFO;

using OutputFunc = BOOL(WINAPI*)(HANDLE, const void*, DWORD, LPDWORD, LPVOID);

static loader::LogLevel to_loader_level(LogLevel level) {
    switch (level) {
    case LogLevel::Debug: return loader::DEBUG;
    case LogLevel::Info: return loader::INFO;
    case LogLevel::Warn: return loader::WARN;
    case LogLevel::Error: return loader::ERR;
    }

    return loader::INFO;
}

static void init_console(const preloader::LoaderConfig& loader_config) {
    const auto& log_level = loader_config.get_log_level();
    if (log_level == "DEBUG") {
        s_console_log_level = loader::DEBUG;
    } else if (log_level == "INFO") {
        s_console_log_level = loader::INFO;
    } else if (log_level == "WARNING") {
        s_console_log_level = loader::WARN;
    } else if (log_level == "ERROR") {
        s_console_log_level = loader::ERR;
    } else {
        MessageBoxA(nullptr,
            std::format("[SPL] Invalid log level: \"{}\"\nIf installed, Stracker's Loader may crash", log_level).c_str(),
            "Error", MB_ICONERROR);
    }

    s_console = GetStdHandle(STD_OUTPUT_HANDLE);
    if (s_console == INVALID_HANDLE_VALUE) {
        MessageBoxA(nullptr, "[SPL] Failed to get console handle", "Error", MB_ICONERROR);
    }
}

void force_open_console() {
    auto& loader_config = preloader::LoaderConfig::get();
    if (!loader_config.get_log_cmd()) {
        open_console();
        s_log_to_cmd = true;
        init_console(loader_config);
    }
}

static void log_raw(LogLevel level, const void* msg, size_t msg_length, const void* time_msg, size_t time_msg_length, OutputFunc write) {
    if (s_log_to_cmd && !s_console) {
        auto& loader_config = preloader::LoaderConfig::get();
        s_log_to_cmd = loader_config.get_log_cmd();
        if (s_log_to_cmd) {
            init_console(loader_config);
        }
    }

    if (s_file && !s_file.is_open()) {
        s_file.open(config::SPL_LOG_FILE, std::ios::out);
        if (!s_file) {
            MessageBoxA(nullptr, "[SPL] Failed to open log file", "Error", MB_ICONERROR);
        }
    }

    if (s_log_to_cmd && s_console != INVALID_HANDLE_VALUE && to_loader_level(level) >= s_console_log_level) {
        SetConsoleTextAttribute(s_console, FOREGROUND_GREEN);
        write(s_console, time_msg, (UINT)time_msg_length, nullptr, nullptr);

        SetConsoleTextAttribute(s_console, level); // See LogLevel enum
        write(s_console, msg, (UINT)msg_length, nullptr, nullptr);
        write(s_console, "\n", 1, nullptr, nullptr);

        SetConsoleTextAttribute(s_console, FOREGROUND_WHITE);
    }
}

static std::string wstring_to_utf8(std::wstring_view str) {
    const int size = WideCharToMultiByte(
        CP_UTF8, 0,
        str.data(), static_cast<int>(str.size()),
        nullptr, 0,
        nullptr, nullptr
    );

    std::string result(size, '\0');
    WideCharToMultiByte(
        CP_UTF8, 0,
        str.data(), static_cast<int>(str.size()),
        result.data(), size,
        nullptr, nullptr
    );

    return result;
}

void log(LogLevel level, const std::string& msg) {
    const auto time = std::format("[ {:%H:%M:%S} | SPL ] ", std::chrono::system_clock::now());
    std::stringstream ss(msg);
    std::string line;
    while (std::getline(ss, line, '\n')) {
        log_raw(level, line.c_str(), line.size(), time.c_str(), time.size(), WriteConsoleA);
        if (s_file) {
            s_file << time << line << '\n' << std::flush;
        }
    }
}

void log(LogLevel level, const std::wstring& msg) {
    const auto time = std::format(L"[ {:%T} | SPL ] ", std::chrono::system_clock::now());
    std::wstringstream ss(msg);
    std::wstring line;
    while (std::getline(ss, line, L'\n')) {
        log_raw(level, line.c_str(), line.size(), time.c_str(), time.size(), WriteConsoleA);
        if (s_file) {
            s_file << wstring_to_utf8(time) << wstring_to_utf8(line) << '\n' << std::flush;
        }
    }
}

}
