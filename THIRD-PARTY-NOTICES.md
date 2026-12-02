# Third-party notices

Weekly Haul includes software made by others. This file lists it, with the licenses that require these notices. It covers the software in the app; credits for comic data are in the README and in the app's About screen.

## Components

| Component | Version | License | Project |
|---|---|---|---|
| Avalonia (Avalonia, Avalonia.Desktop, Avalonia.Themes.Fluent and related packages) | 12.2.0 | MIT | https://github.com/AvaloniaUI/Avalonia |
| ANGLE, Avalonia's build (Avalonia.Angle.Windows.Natives, Windows only) | 2.1.27548.20260419 | BSD 3-Clause | https://github.com/AvaloniaUI/angle |
| .NET Community Toolkit (CommunityToolkit.Mvvm) | 8.4.2 | MIT | https://github.com/CommunityToolkit/dotnet |
| SkiaSharp (SkiaSharp and its native assets for Windows, macOS and Linux) | 3.119.4 | MIT | https://go.microsoft.com/fwlink/?linkid=868515 |
| HarfBuzzSharp (HarfBuzzSharp and its native assets for Windows, macOS and Linux) | 8.3.1.3 | MIT | https://go.microsoft.com/fwlink/?linkid=868515 |
| MicroCom.Runtime | 0.11.7 | MIT | https://github.com/kekekeks/MicroCom |
| Tmds.DBus.Protocol | 0.94.1 | MIT | https://github.com/tmds/Tmds.DBus |
| .NET runtime and libraries (compiled into the app by Native AOT) | 10.0.15 | MIT | https://github.com/dotnet/runtime ([its third-party notices](licenses/dotnet-runtime-THIRD-PARTY-NOTICES.TXT)) |

### Native libraries in SkiaSharp and HarfBuzzSharp

SkiaSharp's and HarfBuzzSharp's native libraries incorporate the projects below. Their copyright notices and license texts are in [licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt), passed on unchanged from the SkiaSharp 3.119.4 native-asset package.

| Library | License (as stated in the notices file) | Notices |
|---|---|---|
| ANGLE | BSD 3-Clause | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| HarfBuzz | "Old MIT" license | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| Skia | BSD 3-Clause | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| etc1 | Apache License 2.0 | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| gif | MPL 1.1 / GPL 2.0 / LGPL 2.1 | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| libpng | libpng license | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| DNG SDK | Adobe DNG SDK License Agreement | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| expat | MIT | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| FreeType | FreeType License or GPL 2.0 (dual) | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| ICU | ICU License | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| imgui | MIT | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| jsoncpp | Public domain, or MIT where public domain isn't recognized | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| libjpeg-turbo | Three BSD-style licenses (including the IJG License) | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| libwebp | BSD 3-Clause | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| libmicrohttpd | LGPL 2.1, or the eCos License for builds without HTTPS | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| piex | Apache License 2.0 | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| SDL | zlib-style license | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| sfntly | Apache License 2.0 | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| SPIR-V Headers | Khronos MIT-style license | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| SPIR-V Tools | Apache License 2.0 | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |
| zlib | zlib license (one file, mozzconf.h, is MPL 1.1 / GPL 2.0 / LGPL 2.1) | [SkiaSharp and HarfBuzzSharp notices](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt) |

## License texts

### MIT License

Applies to Avalonia, SkiaSharp, HarfBuzzSharp, MicroCom.Runtime, Tmds.DBus.Protocol and the .NET runtime.

Avalonia (the first two lines are from the license file in its repository, the last from its NuGet packages):

```text
Copyright (c) AvaloniaUI OÜ
All Rights Reserved
Copyright 2013-2026 © The AvaloniaUI Project
```

SkiaSharp and HarfBuzzSharp:

```text
Copyright (c) 2015-2016 Xamarin, Inc.
Copyright (c) 2017-2018 Microsoft Corporation.
```

MicroCom.Runtime:

```text
Copyright (c) 2021 Nikita Tsukanov
```

Tmds.DBus.Protocol:

```text
Copyright 2006 Alp Toker <alp@atoker.com>
Copyright 2010 Other Contributors
Copyright 2016 Tom Deseyn <tom.deseyn@gmail.com>
```

.NET runtime and libraries:

```text
Copyright (c) .NET Foundation and Contributors
All rights reserved.
```

```text
Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

### MIT License (.NET Community Toolkit)

Applies to the .NET Community Toolkit (CommunityToolkit.Mvvm), as written in its package:

```text
# .NET Community Toolkit

Copyright © .NET Foundation and Contributors

All rights reserved.

## MIT License (MIT)

Permission is hereby granted, free of charge, to any person obtaining a copy of this software and associated documentation files (the “Software”), to deal in the Software without restriction, including without limitation the rights to use, copy, modify, merge, publish, distribute, sublicense, and/or sell copies of the Software, and to permit persons to whom the Software is furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED *AS IS*, WITHOUT WARRANTY OF ANY KIND, EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND NON-INFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
```

### BSD 3-Clause License (ANGLE, Avalonia's build)

Applies to Avalonia.Angle.Windows.Natives, as written in its package:

```text
// Copyright 2018 The ANGLE Project Authors.
// All rights reserved.
//
// Redistribution and use in source and binary forms, with or without
// modification, are permitted provided that the following conditions
// are met:
//
//     Redistributions of source code must retain the above copyright
//     notice, this list of conditions and the following disclaimer.
//
//     Redistributions in binary form must reproduce the above
//     copyright notice, this list of conditions and the following
//     disclaimer in the documentation and/or other materials provided
//     with the distribution.
//
//     Neither the name of TransGaming Inc., Google Inc., 3DLabs Inc.
//     Ltd., nor the names of their contributors may be used to endorse
//     or promote products derived from this software without specific
//     prior written permission.
//
// THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS
// "AS IS" AND ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT
// LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS
// FOR A PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE
// COPYRIGHT OWNER OR CONTRIBUTORS BE LIABLE FOR ANY DIRECT, INDIRECT,
// INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING,
// BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES;
// LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
// CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT
// LIABILITY, OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN
// ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
// POSSIBILITY OF SUCH DAMAGE.
```

## Bundled notices

These files are copied unchanged from the components they belong to:

- [licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt](licenses/SkiaSharp-HarfBuzzSharp-THIRD-PARTY-NOTICES.txt): the native libraries in SkiaSharp and HarfBuzzSharp (from the SkiaSharp 3.119.4 native-asset package)
- [licenses/Avalonia-NOTICE.md](licenses/Avalonia-NOTICE.md): code that Avalonia incorporates (from the Avalonia repository at the 12.2.0 release commit)
- [licenses/CommunityToolkit.Mvvm-ThirdPartyNotices.txt](licenses/CommunityToolkit.Mvvm-ThirdPartyNotices.txt): code that the .NET Community Toolkit incorporates (from the CommunityToolkit.Mvvm 8.4.2 package)
- [licenses/dotnet-runtime-THIRD-PARTY-NOTICES.TXT](licenses/dotnet-runtime-THIRD-PARTY-NOTICES.TXT): code that the .NET runtime incorporates (from dotnet/runtime at v10.0.15)

Keep this file current: when a package that ships with the app is added, removed or updated to a version with a different license, update it and the licenses/ folder in the same pull request.
