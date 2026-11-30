#pragma once

#include <cstdint>
#include <chrono>
#include <vector>

struct Image
{
    std::uint64_t id;
    std::chrono::system_clock::time_point receivedAt;
    std::vector<std::uint8_t> data;
};
