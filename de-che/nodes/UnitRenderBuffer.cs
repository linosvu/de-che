using System;
using Godot;

namespace DeChe.Nodes;

// Presentation only: simulation snapshots remain owned by the core.
#pragma warning disable IDE1006
public partial class UnitRenderBuffer : RefCounted
{
    private Vector3[] _previous = Array.Empty<Vector3>();
    private Vector3[] _next = Array.Empty<Vector3>();
    private Vector3[] _scale = Array.Empty<Vector3>();
    private float[] _facing = Array.Empty<float>();
    private Vector4[] _basis = Array.Empty<Vector4>();
    private float[] _buffer = Array.Empty<float>();
    private Vector4[] _visual = Array.Empty<Vector4>();
    private bool[] _running = Array.Empty<bool>();
    private bool _customData;
    private float _originOffset = 0.875f;
    private bool _dirty = true;
    private bool _interpolating;
    private SimulationManager? _ground;

    public void bind_ground(Node provider)
    {
        _ground = provider as SimulationManager;
        _dirty = true;
    }

    public void configure(float originOffset, bool customData)
    {
        _originOffset = originOffset;
        _customData = customData;
        _dirty = true;
    }

    public void set_visual(int index, int unitId, int activity, int tool) =>
        set_visual_timed(index, unitId, activity, tool, -1f);

    public void set_visual_timed(int index, int unitId, int activity, int tool, float chopStart)
    {
        if (!_customData) return;
        EnsureCapacity(index + 1);
        var old = _visual[index];
        // Negative G encodes a wood-work start clock; other actions retain their phase seed.
        float phase = chopStart >= 0 ? -chopStart - 1f : (unitId * 0.61803398875f) % 1f;
        var next = new Vector4(old.X, phase, activity, tool);
        _dirty |= old != next;
        _visual[index] = next;
    }

    public void set_running(int index, bool running)
    {
        if (!_customData) return;
        EnsureCapacity(index + 1);
        _running[index] = running;
        float motion = MathF.Abs(_visual[index].X);
        float encoded = running ? -motion : motion;
        _dirty |= _visual[index].X != encoded;
        _visual[index].X = encoded;
    }

    private void EnsureCapacity(int count)
    {
        if (_next.Length >= count) return;
        int capacity = Math.Max(count, Math.Max(8, _next.Length * 2));
        Array.Resize(ref _previous, capacity);
        Array.Resize(ref _next, capacity);
        Array.Resize(ref _scale, capacity);
        Array.Resize(ref _facing, capacity);
        Array.Resize(ref _basis, capacity);
        Array.Resize(ref _visual, capacity);
        Array.Resize(ref _running, capacity);
        _dirty = true;
    }

    public void begin_tick(int count)
    {
        EnsureCapacity(count);
        _dirty |= _interpolating;
        Array.Copy(_next, _previous, count);
        if (_customData)
            for (int i = 0; i < count; i++)
            {
                _dirty |= _visual[i].X != 0;
                _visual[i].X = 0;
            }
        _interpolating = false;
    }

    public void set_target(int index, Vector3 position, float facing, Vector3 scale, bool reset)
    {
        EnsureCapacity(index + 1);
        if (reset || _scale[index] != scale || _facing[index] != facing)
        {
            var (sin, cos) = MathF.SinCos(facing);
            _basis[index] = new Vector4(cos * scale.X, sin * scale.X, -sin * scale.Z, cos * scale.Z);
            _scale[index] = scale;
            _facing[index] = facing;
            _dirty = true;
        }
        if (reset) _previous[index] = position;
        if (_customData)
        {
            // Simulation displacement is per fixed 50ms tick, independent of playback speed.
            float motion = reset ? 0 : Math.Clamp(position.DistanceTo(_previous[index]) / (0.05f * 1.6f), 0, 3f);
            // Negative motion selects run explicitly, even when collision/arrival slows it.
            if (_running[index]) motion = -motion;
            _dirty |= _visual[index].X != motion;
            _visual[index].X = motion;
        }
        _dirty |= _next[index] != position || reset;
        _next[index] = position;
        _interpolating |= _previous[index] != position;
    }

    public Vector3 sample_position(int index, float fraction)
    {
        var p = _previous[index].Lerp(_next[index], Math.Clamp(fraction, 0f, 1f));
        if (_ground?.GroundSurface is { } surface) p.Y = surface.Sample(p.X, p.Z);
        return p;
    }

    public float sample_facing(int index) => _facing[index];

    public void remove_swap(int index, int last)
    {
        if (index != last)
        {
            _previous[index] = _previous[last];
            _next[index] = _next[last];
            _scale[index] = _scale[last];
            _facing[index] = _facing[last];
            _basis[index] = _basis[last];
            _visual[index] = _visual[last];
            _running[index] = _running[last];
        }
        _dirty = true;
    }

    public void render(MultiMesh mesh, int count, float fraction)
    {
        int colorFloats = mesh.UseColors ? 4 : 0;
        int stride = 12 + colorFloats + (_customData ? 4 : 0);
        int floats = mesh.InstanceCount * stride;
        if (_buffer.Length != floats)
        {
            Array.Resize(ref _buffer, floats);
            _dirty = true;
        }
        if (!_dirty && !_interpolating) return;
        float t = Math.Clamp(fraction, 0f, 1f);
        var surface = _ground?.GroundSurface;
        for (int i = 0; i < count; i++)
        {
            var p = _previous[i].Lerp(_next[i], t);
            if (surface is not null) p.Y = surface.Sample(p.X, p.Z);
            var b = _basis[i];
            int o = i * stride;
            // RenderingServer's 3D transform buffer: three rows of four floats.
            _buffer[o] = b.X; _buffer[o + 1] = 0; _buffer[o + 2] = b.Y; _buffer[o + 3] = p.X;
            _buffer[o + 4] = 0; _buffer[o + 5] = _scale[i].Y; _buffer[o + 6] = 0;
            _buffer[o + 7] = p.Y + _originOffset * _scale[i].Y;
            _buffer[o + 8] = b.Z; _buffer[o + 9] = 0; _buffer[o + 10] = b.W; _buffer[o + 11] = p.Z;
            if (colorFloats != 0)
                for (int c = 12; c < 16; c++) _buffer[o + c] = 1f;
            if (_customData)
            {
                var v = _visual[i];
                int custom = o + 12 + colorFloats;
                _buffer[custom] = v.X; _buffer[custom + 1] = v.Y;
                _buffer[custom + 2] = v.Z; _buffer[custom + 3] = v.W;
            }
        }
        mesh.Buffer = _buffer;
        _dirty = false;
        if (t >= 1f) _interpolating = false;
    }
}
