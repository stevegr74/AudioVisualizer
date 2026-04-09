using AudioVisualizer.Visualizers;

namespace AudioVisualizer;

public static class VisualizerRegistry
{
    public static Dictionary<VisualizerType, IVisualizer> Create()
    {
        return new Dictionary<VisualizerType, IVisualizer>
        {
            { VisualizerType.AudioMeter, new AudioMeterVisualizer() },
            { VisualizerType.GraphicEqualizer, new GraphicEqualizerVisualizer() }
        };
    }
}