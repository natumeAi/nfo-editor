using System.Reflection;
using LiveNfoEditor.Core.Images;

namespace LiveNfoEditor.Core.Tests;

public sealed class ImageContractTests
{
    [Theory]
    [InlineData(ImageAssetPurpose.Poster, ImageActualFormat.Jpeg, "poster.jpg")]
    [InlineData(ImageAssetPurpose.Poster, ImageActualFormat.Png, "poster.png")]
    [InlineData(ImageAssetPurpose.Fanart, ImageActualFormat.Jpeg, "fanart.jpg")]
    [InlineData(ImageAssetPurpose.Fanart, ImageActualFormat.Png, "fanart.png")]
    public void SuccessfulInspectionUsesActualFormatForCanonicalName(
        ImageAssetPurpose purpose,
        ImageActualFormat actualFormat,
        string expectedFileName)
    {
        ImageInspectionResult result = ImageInspectionResult.CreateSuccess(
            purpose,
            actualFormat,
            pixelWidth: 1920,
            pixelHeight: 1080);

        Assert.True(result.IsSuccess);
        Assert.Equal(purpose, result.Purpose);
        Assert.Equal(actualFormat, result.ActualFormat);
        Assert.Equal(1920, result.PixelWidth);
        Assert.Equal(1080, result.PixelHeight);
        Assert.Equal(expectedFileName, result.CanonicalFileName);
        Assert.Equal(expectedFileName, Path.GetFileName(expectedFileName));
    }

    [Fact]
    public void FailureInspectionContainsNoImageOrPathDetails()
    {
        ImageInspectionResult result = ImageInspectionResult.CreateFailure(
            ImageInspectionStatus.AccessDenied);

        Assert.False(result.IsSuccess);
        Assert.Null(result.Purpose);
        Assert.Null(result.ActualFormat);
        Assert.Null(result.PixelWidth);
        Assert.Null(result.PixelHeight);
        Assert.Null(result.CanonicalFileName);
    }

    [Fact]
    public void PreviewDataDefensivelyCopiesPixelBytes()
    {
        byte[] pixels = [1, 2, 3, 4, 5, 6, 7, 8];
        var preview = new ImagePreviewData(
            pixelWidth: 2,
            pixelHeight: 1,
            stride: 8,
            ImagePreviewPixelFormat.Bgra32,
            pixels);

        pixels[0] = 99;

        Assert.Equal([1, 2, 3, 4, 5, 6, 7, 8], preview.Pixels.ToArray());
    }

    [Theory]
    [InlineData(4, 8, true)]
    [InlineData(8, 7, false)]
    public void PreviewDataRejectsContradictoryBufferShape(
        int stride,
        int bufferLength,
        bool expectedStrideFailure)
    {
        Action create = () => _ = new ImagePreviewData(
                pixelWidth: 2,
                pixelHeight: 1,
                stride,
                ImagePreviewPixelFormat.Bgra32,
                new byte[bufferLength]);

        if (expectedStrideFailure)
        {
            Assert.Throws<ArgumentOutOfRangeException>(create);
        }
        else
        {
            Assert.Throws<ArgumentException>(create);
        }
    }

    [Fact]
    public void PreviewResultRequiresSuccessfulInspection()
    {
        ImageInspectionResult failure = ImageInspectionResult.CreateFailure(
            ImageInspectionStatus.InvalidContent);
        var preview = new ImagePreviewData(
            pixelWidth: 1,
            pixelHeight: 1,
            stride: 4,
            ImagePreviewPixelFormat.Bgra32,
            new byte[4]);

        Assert.Throws<ArgumentException>(
            () => ImagePreviewResult.CreateSuccess(failure, preview));
    }

    [Fact]
    public void PublicImageContractsAreWpfAndFileSystemFree()
    {
        Assembly coreAssembly = typeof(ImageAssetPurpose).Assembly;
        Assert.DoesNotContain(
            coreAssembly.GetReferencedAssemblies(),
            static reference => reference.Name is
                "PresentationCore" or "PresentationFramework");

        Type[] imageTypes = coreAssembly.GetExportedTypes()
            .Where(static type => type.Namespace == "LiveNfoEditor.Core.Images")
            .ToArray();
        Assert.NotEmpty(imageTypes);

        foreach (Type type in imageTypes)
        {
            IEnumerable<Type> signatureTypes = GetPublicSignatureTypes(type);
            Assert.DoesNotContain(
                signatureTypes,
                static signatureType => IsForbiddenPublicType(signatureType));
        }
    }

    [Fact]
    public void PublicImageAsyncMethodsUseSuffixAndCancellationToken()
    {
        Type[] serviceTypes =
        [
            typeof(IImageAssetService),
            typeof(IImageAssetScanner),
            typeof(IImageFileReadOperations),
            typeof(IImageFileConflictDetector),
            typeof(IImageFileWriteOperations),
            typeof(IImageTemporaryFile),
            typeof(IImageFileSaveService),
        ];
        MethodInfo[] methods = serviceTypes
            .SelectMany(static type => type.GetMethods())
            .ToArray();

        Assert.All(
            methods,
            static method =>
            {
                Assert.EndsWith("Async", method.Name, StringComparison.Ordinal);
                Assert.Equal(
                    typeof(CancellationToken),
                    method.GetParameters()[^1].ParameterType);
            });
    }

    [Fact]
    public void ImageContractsDoNotReuseNfoWriteBoundaries()
    {
        Assembly coreAssembly = typeof(ImageAssetPurpose).Assembly;
        Type[] imageTypes = coreAssembly.GetExportedTypes()
            .Where(static type => type.Namespace == "LiveNfoEditor.Core.Images")
            .ToArray();

        Assert.All(
            imageTypes,
            type => Assert.DoesNotContain(
                GetPublicSignatureTypes(type),
                static signatureType => string.Equals(
                    signatureType.Namespace,
                    "LiveNfoEditor.Core.Nfo",
                    StringComparison.Ordinal)));
    }

    private static IEnumerable<Type> GetPublicSignatureTypes(Type type)
    {
        IEnumerable<Type> propertyTypes = type.GetProperties()
            .Select(static property => property.PropertyType);
        IEnumerable<Type> methodTypes = type.GetMethods()
            .Where(method => method.DeclaringType == type)
            .SelectMany(
                static method => method.GetParameters()
                    .Select(static parameter => parameter.ParameterType)
                    .Append(method.ReturnType));
        IEnumerable<Type> constructorTypes = type.GetConstructors()
            .SelectMany(
                static constructor => constructor.GetParameters()
                    .Select(static parameter => parameter.ParameterType));
        return propertyTypes.Concat(methodTypes).Concat(constructorTypes);
    }

    private static bool IsForbiddenPublicType(Type type)
    {
        Type inspectedType = type.IsArray ? type.GetElementType()! : type;
        if (inspectedType.IsGenericType)
        {
            return inspectedType.GetGenericArguments().Any(IsForbiddenPublicType);
        }

        string? fullName = inspectedType.FullName;
        return fullName?.StartsWith("System.Windows", StringComparison.Ordinal) == true
            || typeof(Stream).IsAssignableFrom(inspectedType)
            || inspectedType == typeof(FileInfo)
            || inspectedType == typeof(DirectoryInfo);
    }
}
