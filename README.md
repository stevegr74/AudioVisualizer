# AudioVisualizer

A standalone audio visualizer built in native C#.

This project captures system audio output and renders real-time visualizations, inspired by classic tools like Winamp and MilkDrop.

## Goals

- No NuGet packages
- No third-party libraries
- Pure .NET / WinForms
- Real-time system audio (WASAPI loopback)
- Iterative development, not over-engineered

## Features

- Stereo audio meter
- Graphic equalizer (FFT-based)
- Multiple visualizers with switching
- Fullscreen mode
- Clickable and keyboard controls

## Controls

- `1` → Audio Meter  
- `2` → Graphic Equalizer  
- `Tab` → Cycle visualizers  
- `F11` → Toggle fullscreen  
- `Esc` → Exit fullscreen  
- Mouse → Click top-right selector  

## Structure
Audio/
AudioEngine.cs
LoopbackAudioCapture.cs
AudioMeter.cs
FftUtility.cs

Visualizers/
IVisualizer.cs
AudioMeterVisualizer.cs
GraphicEqualizerVisualizer.cs
VisualizerType.cs

UI/
MainForm.cs

Program.cs
VisualizerRegistry.cs


## Notes

- The equalizer uses WASAPI loopback capture and a custom FFT implementation.
- No external dependencies are used.
- This is an evolving project focused on experimentation and iteration.

## Roadmap

- Improve spectrum tuning and responsiveness
- Add additional visualizers (waveform, radial, etc.)
- Introduce visual presets and transitions
- Improve rendering effects and polish

## Running

```bash
dotnet run
```

This is a personal project built for exploration and learning.
