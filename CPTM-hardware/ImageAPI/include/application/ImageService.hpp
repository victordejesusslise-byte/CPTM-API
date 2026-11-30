#pragma once

#include <cstdint>
#include <optional>
#include <vector>

#include "application/IImageRepository.hpp"

class ImageService
{
private:
    IImageRepository& repository;

public:
    explicit ImageService(IImageRepository& repository);

    std::uint64_t saveImage(
        std::vector<std::uint8_t> data
    );

    std::optional<Image> getImage(
        std::uint64_t id
    ) const;

    std::vector<Image> getAllImages() const;
};
