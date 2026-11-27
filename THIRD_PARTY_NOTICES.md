# Компоненты Led Slicer

Версии прямых зависимостей закреплены в файлах проектов. Этот список сопровождает внутреннюю предварительную сборку; перед публичным распространением необходимо собрать полные лицензионные уведомления всех транзитивных и нативных компонентов выбранной платформы.

| Компонент | Версия | Лицензия / источник |
| --- | --- | --- |
| .NET | 10 | MIT и уведомления runtime: https://github.com/dotnet/runtime |
| Avalonia, Desktop, Fluent | 12.1.4 | MIT: https://github.com/AvaloniaUI/Avalonia |
| CommunityToolkit.Mvvm | 8.4.2 | MIT: https://github.com/CommunityToolkit/dotnet |
| Microsoft.Extensions.DependencyInjection | 10.0.8 | MIT: https://github.com/dotnet/runtime |
| Apache log4net | 3.6.0 | Apache 2.0: https://logging.apache.org/log4net/ |

FFmpeg/ffprobe — отдельные исполняемые файлы, вызываемые через процессы. В стандартные пакеты CI они не включаются. Для локальной Windows-поставки могут копироваться из уже загруженной сборки вместе с её лицензией. Конкретная лицензия, исходный код и условия распространения зависят от конфигурации этой сборки: https://ffmpeg.org/legal.html . Страница поставщика локальной сборки: https://www.gyan.dev/ffmpeg/builds/ .

Тестовые зависимости (не входят в приложение): xUnit, Microsoft.NET.Test.Sdk и Avalonia.Headless.
