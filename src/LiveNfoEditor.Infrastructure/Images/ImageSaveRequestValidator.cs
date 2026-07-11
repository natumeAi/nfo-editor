using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Infrastructure.Images;

public sealed class ImageSaveRequestValidator : IImageSaveRequestValidator
{
    private readonly IImageAssetService imageAssetService;

    public ImageSaveRequestValidator(IImageAssetService imageAssetService)
    {
        this.imageAssetService = imageAssetService
            ?? throw new ArgumentNullException(nameof(imageAssetService));
    }

    public async Task<ImageSavePreflightResult> ValidateAsync(
        ImageSaveRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return CreateResult(ImageSavePreflightStatus.Canceled);
        }

        if (!ImageSavePathValidator.TryNormalize(
            request,
            out string normalizedRoot,
            out _,
            out string? sourceFilePath))
        {
            return CreateResult(ImageSavePreflightStatus.InvalidRequest);
        }

        if (request.Operation == ImageSaveOperation.Delete)
        {
            return CreateResult(ImageSavePreflightStatus.Valid);
        }

        return await ValidateContentCoreAsync(
            request,
            normalizedRoot,
            sourceFilePath!,
            ImageSourceKind.ExplicitUserSelection,
            cancellationToken).ConfigureAwait(false);
    }

    public async Task<ImageSavePreflightResult> ValidateContentAsync(
        ImageSaveRequest request,
        string imageFilePath,
        ImageSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (cancellationToken.IsCancellationRequested)
        {
            return CreateResult(ImageSavePreflightStatus.Canceled);
        }

        if (string.IsNullOrWhiteSpace(imageFilePath)
            || !Enum.IsDefined(sourceKind)
            || request.Operation != ImageSaveOperation.Replace
            || request.ReplacementSource is null
            || !ImageSavePathValidator.TryNormalize(
                request,
                out string normalizedRoot,
                out _,
                out _))
        {
            return CreateResult(ImageSavePreflightStatus.InvalidRequest);
        }

        return await ValidateContentCoreAsync(
            request,
            normalizedRoot,
            imageFilePath,
            sourceKind,
            cancellationToken).ConfigureAwait(false);
    }

    private async Task<ImageSavePreflightResult> ValidateContentCoreAsync(
        ImageSaveRequest request,
        string normalizedRoot,
        string imageFilePath,
        ImageSourceKind sourceKind,
        CancellationToken cancellationToken)
    {
        ImageInspectionResult inspection;
        try
        {
            inspection = await imageAssetService.InspectAsync(
                new ImageReadRequest(
                    normalizedRoot,
                    imageFilePath,
                    request.Purpose,
                    sourceKind),
                cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return CreateResult(ImageSavePreflightStatus.Canceled);
        }
        catch (Exception exception) when (
            ImageFileExceptionClassifier.IsExpected(exception))
        {
            return CreateResult(ImageSavePreflightStatus.AccessFailed);
        }

        if (inspection.Status == ImageInspectionStatus.Canceled)
        {
            return CreateResult(ImageSavePreflightStatus.Canceled);
        }

        if (!inspection.IsSuccess)
        {
            bool accessFailure = inspection.Status is
                ImageInspectionStatus.FileNotFound or
                ImageInspectionStatus.AccessDenied or
                ImageInspectionStatus.FileLocked or
                ImageInspectionStatus.AccessFailed;
            return CreateResult(
                accessFailure
                    ? ImageSavePreflightStatus.AccessFailed
                    : ImageSavePreflightStatus.InvalidRequest);
        }

        ImageInspectionResult planned = request.ReplacementSource!.Inspection;
        bool matchesPlan = inspection.Purpose == planned.Purpose
            && inspection.ActualFormat == planned.ActualFormat
            && string.Equals(
                inspection.CanonicalFileName,
                planned.CanonicalFileName,
                StringComparison.Ordinal);
        return CreateResult(
            matchesPlan
                ? ImageSavePreflightStatus.Valid
                : ImageSavePreflightStatus.InvalidRequest);
    }

    private static ImageSavePreflightResult CreateResult(
        ImageSavePreflightStatus status)
    {
        return new ImageSavePreflightResult(status);
    }
}
