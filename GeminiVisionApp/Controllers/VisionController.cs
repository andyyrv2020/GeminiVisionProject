using GeminiVisionApp.Models;
using GeminiVisionApp.Services;
using Microsoft.AspNetCore.Mvc;

namespace GeminiVisionApp.Controllers;

[ApiController]
[Route("api/[controller]")]
public class VisionController : ControllerBase
{
    private readonly IGeminiVisionService _visionService;
    private readonly ILogger<VisionController> _logger;

    public VisionController(IGeminiVisionService visionService, ILogger<VisionController> logger)
    {
        _visionService = visionService ?? throw new ArgumentNullException(nameof(visionService));
        _logger = logger ?? throw new ArgumentNullException(nameof(logger));
    }

    /// <summary>
    /// Приема качена снимка (multipart/form-data) и текстов промпт и връща описание от Gemini AI.
    /// </summary>
    [HttpPost("analyze")]
    public async Task<ActionResult<ImageAnalysisResult>> Analyze(
        [FromForm] IFormFile? image,
        [FromForm] string? prompt,
        [FromForm] string? model,
        CancellationToken cancellationToken = default)
    {
        if (image == null || image.Length == 0)
        {
            return BadRequest(new ImageAnalysisResult
            {
                Success = false,
                ErrorMessage = "Моля, изберете и качете валидно изображение."
            });
        }

        using var memoryStream = new MemoryStream();
        await image.CopyToAsync(memoryStream, cancellationToken);

        var request = new ImageAnalysisRequest
        {
            ImageBytes = memoryStream.ToArray(),
            MimeType = string.IsNullOrWhiteSpace(image.ContentType) ? "image/png" : image.ContentType,
            FileName = image.FileName,
            Prompt = string.IsNullOrWhiteSpace(prompt)
                ? "Опиши подробно какво се вижда на това изображение на български език. Посочи основните обекти, цветове, текст и контекст."
                : prompt,
            ModelName = string.IsNullOrWhiteSpace(model) ? "gemini-3.5-flash-lite" : model
        };

        _logger.LogInformation("Анализиране на изображение '{FileName}' ({Size} байта) с модел {Model}",
            request.FileName, request.ImageBytes.Length, request.ModelName);

        var result = await _visionService.AnalyzeImageAsync(request, cancellationToken);
        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("compare")]
    public async Task<ActionResult<ModelComparisonResult>> CompareModels(
    [FromForm] IFormFile? image,
    [FromForm] string? prompt,
    CancellationToken cancellationToken = default)
    {
        if (image == null || image.Length == 0)
        {
            return BadRequest(new
            {
                errorMessage = "Моля, качете изображение за сравнение."
            });
        }

        using var memoryStream = new MemoryStream();
        await image.CopyToAsync(memoryStream, cancellationToken);

        var imageBytes = memoryStream.ToArray();

        var comparisonPrompt = string.IsNullOrWhiteSpace(prompt)
            ? "Разчети целия текст от изображението. Ако има таблица, извлечи всички редове и колони."
            : prompt.Trim();

        var flashLiteResult = await _visionService.AnalyzeImageAsync(
            new ImageAnalysisRequest
            {
                ImageBytes = imageBytes,
                MimeType = image.ContentType,
                FileName = image.FileName,
                Prompt = comparisonPrompt,
                ModelName = "gemini-3.5-flash-lite"
            },
            cancellationToken);

        var flashResult = await _visionService.AnalyzeImageAsync(
            new ImageAnalysisRequest
            {
                ImageBytes = imageBytes,
                MimeType = image.ContentType,
                FileName = image.FileName,
                Prompt = comparisonPrompt,
                ModelName = "gemini-3.8-flash"
            },
            cancellationToken);

        var comparison = new ModelComparisonResult
        {
            FlashLiteResult = flashLiteResult,
            FlashResult = flashResult
        };

        return Ok(comparison);
    }

    [HttpPost("compare-images")]
    public async Task<ActionResult<ImageAnalysisResult>> CompareImages(
    [FromForm] IFormFile? image1,
    [FromForm] IFormFile? image2,
    [FromForm] string? prompt,
    CancellationToken cancellationToken = default)
    {
        if (image1 == null || image1.Length == 0 ||
            image2 == null || image2.Length == 0)
        {
            return BadRequest(new
            {
                errorMessage = "Моля, качете и двете изображения."
            });
        }

        using var stream1 = new MemoryStream();
        using var stream2 = new MemoryStream();

        await image1.CopyToAsync(stream1, cancellationToken);
        await image2.CopyToAsync(stream2, cancellationToken);

        var firstRequest = new ImageAnalysisRequest
        {
            ImageBytes = stream1.ToArray(),
            MimeType = string.IsNullOrWhiteSpace(image1.ContentType) ? "image/png" : image1.ContentType,
            FileName = image1.FileName,
            ModelName = "gemini-3.5-flash-lite"
        };

        var secondRequest = new ImageAnalysisRequest
        {
            ImageBytes = stream2.ToArray(),
            MimeType = string.IsNullOrWhiteSpace(image2.ContentType) ? "image/png" : image2.ContentType,
            FileName = image2.FileName,
            ModelName = "gemini-3.5-flash-lite"
        };

        var comparisonPrompt = string.IsNullOrWhiteSpace(prompt)
            ? "Сравни двете изображения. Опиши подробно приликите и разликите между тях на български език."
            : prompt;

        var result = await _visionService.CompareImagesAsync(
            firstRequest,
            secondRequest,
            comparisonPrompt,
            cancellationToken);

        if (!result.Success)
        {
            return BadRequest(result);
        }

        return Ok(result);
    }

    /// <summary>
    /// Връща статус на услугата за проверка на работоспособността.
    /// </summary>
    [HttpGet("health")]
    public IActionResult Health()
    {
        return Ok(new
        {
            Status = "Healthy",
            Service = "Gemini Multimodal Vision API",
            Timestamp = DateTime.UtcNow
        });
    }


}
