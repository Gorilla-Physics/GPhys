using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace uGIF
{
    public class GIFEncoder
    {
        public bool useGlobalColorTable = false;
        public Color32? transparent = null;
        public int repeat = -1;
        public int dispose = -1;
        public int quality = 10;

        public float FPS
        {
            set { delay = Mathf.RoundToInt(100f / value); }
        }

        public void AddFrame(Image im)
        {
            if (im == null)
                throw new ArgumentNullException("im");
            if (!started)
                throw new InvalidOperationException("Start() must be called before AddFrame()");

            if (firstFrame)
            {
                width = im.width;
                height = im.height;
            }

            pixels = im.pixels;
            RemapPixels();
            pixels = null;
            if (firstFrame)
            {
                WriteLSD();
                WritePalette();
                if (repeat >= 0)
                {
                    WriteNetscapeExt();
                }
            }

            WriteGraphicCtrlExt();
            WriteImageDesc();
            if (!firstFrame && !useGlobalColorTable)
            {
                WritePalette();
            }
            WritePixels();
            firstFrame = false;
        }

        public void Finish()
        {
            if (!started)
                throw new InvalidOperationException("Start() must be called before Finish()");

            started = false;

            ms.WriteByte(0x3b);
            ms.Flush();

            transIndex = 0;
            pixels = null;
            indexedPixels = null;
            prevIndexedPixels = null;
            colorTab = null;
            firstFrame = true;
            nq = null;
        }

        public void Start(MemoryStream os)
        {
            if (os == null)
                throw new ArgumentNullException("os");
            ms = os;
            started = true;
            WriteString("GIF89a");
        }

        private void RemapPixels()
        {
            int len = pixels.Length;
            indexedPixels = new byte[len];

            if (firstFrame || !useGlobalColorTable)
            {
                nq = new NeuQuant(pixels, len, quality);
                colorTab = nq.Process();
            }

            for (int i = 0; i < len; i++)
            {
                int index = nq.Map(pixels[i].r & 0xff, pixels[i].g & 0xff, pixels[i].b & 0xff);
                usedEntry[index] = true;
                indexedPixels[i] = (byte)index;

                if (dispose == 1 && prevIndexedPixels != null)
                {
                    if (indexedPixels[i] == prevIndexedPixels[i])
                    {
                        indexedPixels[i] = (byte)transIndex;
                    }
                    else
                    {
                        prevIndexedPixels[i] = (byte)index;
                    }
                }
            }
            colorDepth = 8;
            palSize = 7;
            if (transparent.HasValue)
            {
                var c = transparent.Value;
                transIndex = nq.Map(c.b, c.g, c.r);
            }

            if (dispose == 1 && prevIndexedPixels == null)
                prevIndexedPixels = indexedPixels.Clone() as byte[];
        }

        private int FindClosest(Color32 c)
        {
            if (colorTab == null)
                return -1;
            int r = c.r;
            int g = c.g;
            int b = c.b;
            int minpos = 0;
            int dmin = 256 * 256 * 256;
            int len = colorTab.Length;
            for (int i = 0; i < len;)
            {
                int dr = r - (colorTab[i++] & 0xff);
                int dg = g - (colorTab[i++] & 0xff);
                int db = b - (colorTab[i] & 0xff);
                int d = dr * dr + dg * dg + db * db;
                int index = i / 3;
                if (usedEntry[index] && (d < dmin))
                {
                    dmin = d;
                    minpos = index;
                }
                i++;
            }
            return minpos;
        }

        private void WriteGraphicCtrlExt()
        {
            ms.WriteByte(0x21);
            ms.WriteByte(0xf9);
            ms.WriteByte(4);
            int transp,
                disp;
            if (transparent == null)
            {
                transp = 0;
                disp = 0;
            }
            else
            {
                transp = 1;
                disp = 2;
            }
            if (dispose >= 0)
            {
                disp = dispose & 7;
            }
            disp <<= 2;

            ms.WriteByte(Convert.ToByte(0 | disp | 0 | transp));

            WriteShort(delay);
            ms.WriteByte(Convert.ToByte(transIndex));
            ms.WriteByte(0);
        }

        private void WriteImageDesc()
        {
            ms.WriteByte(0x2c);
            WriteShort(0);
            WriteShort(0);
            WriteShort(width);
            WriteShort(height);
            ms.WriteByte(0);
        }

        private void WriteLSD()
        {
            WriteShort(width);
            WriteShort(height);
            ms.WriteByte(Convert.ToByte(0x80 | 0x70 | 0x00 | palSize));

            ms.WriteByte(0);
            ms.WriteByte(0);
        }

        private void WriteNetscapeExt()
        {
            ms.WriteByte(0x21);
            ms.WriteByte(0xff);
            ms.WriteByte(11);
            WriteString("NETSCAPE" + "2.0");
            ms.WriteByte(3);
            ms.WriteByte(1);
            WriteShort(repeat);
            ms.WriteByte(0);
        }

        private void WritePalette()
        {
            ms.Write(colorTab, 0, colorTab.Length);
            int n = (3 * 256) - colorTab.Length;
            for (int i = 0; i < n; i++)
            {
                ms.WriteByte(0);
            }
        }

        private void WritePixels()
        {
            LZWEncoder encoder = new LZWEncoder(width, height, indexedPixels, colorDepth);
            encoder.Encode(ms);
        }

        private void WriteShort(int value)
        {
            ms.WriteByte(Convert.ToByte(value & 0xff));
            ms.WriteByte(Convert.ToByte((value >> 8) & 0xff));
        }

        private void WriteString(String s)
        {
            char[] chars = s.ToCharArray();
            for (int i = 0; i < chars.Length; i++)
            {
                ms.WriteByte((byte)chars[i]);
            }
        }

        private int delay = 0;
        private int width;
        private int height;
        private int transIndex;
        private bool started = false;
        private MemoryStream ms;
        private Color32[] pixels;
        private byte[] indexedPixels;
        private byte[] prevIndexedPixels;
        private int colorDepth;
        private byte[] colorTab;
        private bool[] usedEntry = new bool[256];
        private int palSize = 7;
        private bool firstFrame = true;
        private NeuQuant nq;
    }
}