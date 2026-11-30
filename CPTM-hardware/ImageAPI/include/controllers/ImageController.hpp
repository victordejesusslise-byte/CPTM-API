#pragma once

#include "crow.h"
#include "application/ImageService.hpp"

class ImageController
{
private:
    ImageService& service;

public:
    explicit ImageController(ImageService& service);

    void registerRoutes(crow::SimpleApp& app);
};
