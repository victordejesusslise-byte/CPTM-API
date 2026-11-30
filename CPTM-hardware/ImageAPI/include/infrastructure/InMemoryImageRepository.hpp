#pragma once

#include <cstdint>
#include <mutex>
#include <optional>
#include <vector>

#include "application/IImageRepository.hpp"

class InMemoryImageRepository : public IImageRepository
{
private:
    std::vector<Image> images;
    std::uint64_t nextId = 1;

    mutable std::mutex mutex;

public:
    std::uint64_t save(Image image) override;

    std::optional<Image> findById(
        std::uint64_t id
    ) const override;

    std::vector<Image> findAll() const override;
};
