using System;

namespace Applications
{
    public class AppImage
    {
        public enum ImageTypeEnum
        {
            PNG = 0,
            JPG,
            Other
        }

        public ImageTypeEnum ImageType { get; set; } = ImageTypeEnum.PNG;

        public double FileSizeInMB { get; private set; }

        public double WidthPixels { get; private set; }

        public double HeightPixels { get; private set; }

        public AppFile MyAppFile { get; private set; } = new();

        public double AspectRatio => HeightPixels <= 0 ? 0 : WidthPixels / HeightPixels;

        public double MegaPixels => Math.Round((WidthPixels * HeightPixels) / 1_000_000d, 2, MidpointRounding.AwayFromZero);

        public bool IsHighResolution => MegaPixels >= 8;

        public void UpdateDimensions(double widthPixels, double heightPixels)
        {
            if (widthPixels <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(widthPixels), "Width must be positive.");
            }

            if (heightPixels <= 0)
            {
                throw new ArgumentOutOfRangeException(nameof(heightPixels), "Height must be positive.");
            }

            WidthPixels = widthPixels;
            HeightPixels = heightPixels;
        }

        public void UpdateFileSizeFromBytes(long totalBytes)
        {
            if (totalBytes < 0)
            {
                throw new ArgumentOutOfRangeException(nameof(totalBytes), "Size cannot be negative.");
            }

            FileSizeInMB = Math.Round(totalBytes / 1024d / 1024d, 2, MidpointRounding.AwayFromZero);
        }

        public void AttachFile(AppFile file)
        {
            ArgumentNullException.ThrowIfNull(file);
            MyAppFile = file;
        }

        public override string ToString() => $"{ImageType} image ({WidthPixels} x {HeightPixels})";
    }
}

        