#pragma once

#include <cstdint>
#include <optional>
#include <vector>

#include "domain/Image.hpp"

class IImageRepository
{
public:
    virtual ~IImageRepository() = default;

    virtual std::uint64_t save(Image image) = 0;

    virtual std::optional<Image> findById(
        std::uint64_t id
    ) const = 0;

    virtual std::vector<Image> findAll() const = 0;
};
