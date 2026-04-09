using AudioVisualizer.Audio;

namespace AudioVisualizer.Visualizers;

public interface IVisualizer : IDisposable
{
    string Name { get; }
    void Update(AudioEngine audio);
    void Render(Graphics g, Rectangle bounds);
}