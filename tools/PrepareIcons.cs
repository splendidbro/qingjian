using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;

// Format conversion only: preserve the approved artwork and its alpha channel.
internal static class PrepareIcons
{
    static byte[] Png(Bitmap source, int size)
    {
        using (Bitmap bitmap = new Bitmap(size, size, PixelFormat.Format32bppArgb))
        using (Graphics g = Graphics.FromImage(bitmap))
        using (MemoryStream stream = new MemoryStream())
        using (ImageAttributes attributes = new ImageAttributes())
        {
            g.Clear(Color.Transparent);
            g.CompositingMode = CompositingMode.SourceCopy;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            attributes.SetWrapMode(WrapMode.TileFlipXY);
            g.DrawImage(source, new Rectangle(0, 0, size, size), 0, 0, source.Width, source.Height, GraphicsUnit.Pixel, attributes);
            bitmap.Save(stream, ImageFormat.Png);
            return stream.ToArray();
        }
    }
    public static int Main(string[] args)
    {
        string destination = args[2]; Directory.CreateDirectory(destination);
        using (Bitmap notebook = new Bitmap(args[0]))
        using (Bitmap pin = new Bitmap(args[1]))
        {
            File.WriteAllBytes(Path.Combine(destination, "notebook.png"), Png(notebook, 256));
            File.WriteAllBytes(Path.Combine(destination, "pin.png"), Png(pin, 64));
            int[] sizes = { 16, 20, 24, 32, 40, 48, 64, 128, 256 };
            List<byte[]> frames = new List<byte[]>();
            foreach (int size in sizes) frames.Add(Png(notebook, size));
            using (BinaryWriter writer = new BinaryWriter(File.Create(Path.Combine(destination, "qingjian.ico"))))
            {
                writer.Write((ushort)0); writer.Write((ushort)1); writer.Write((ushort)sizes.Length);
                int offset = 6 + sizes.Length * 16;
                for (int i = 0; i < sizes.Length; i++)
                {
                    writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i])); writer.Write((byte)(sizes[i] == 256 ? 0 : sizes[i]));
                    writer.Write((byte)0); writer.Write((byte)0); writer.Write((ushort)1); writer.Write((ushort)32);
                    writer.Write(frames[i].Length); writer.Write(offset); offset += frames[i].Length;
                }
                foreach (byte[] frame in frames) writer.Write(frame);
            }
        }
        Console.WriteLine("Prepared embedded notebook, pin and multi-resolution Windows icon.");
        return 0;
    }
}
