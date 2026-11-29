namespace GroundWar.Sim.Map;

/// <summary>
/// A grid of lists (one per square) that only allocates where something is filed. Squares are grouped in blocks
/// of 16 x 16; a block's slots are made the first time anything is filed in it, and a square's list the first time
/// anything is filed in that square. A 20 km map at 10 m squares has 4 million squares, which as plain lists cost
/// hundreds of MB per grid; empty country here costs one null per block (125 x 125 for 20 km).
/// See docs/systems/map-and-cover.md, "Huge maps".
/// </summary>
public sealed class SparseBuckets<T>
{
    private const int BlockShift = 4;
    private const int BlockSize = 1 << BlockShift;
    private const int BlockMask = BlockSize - 1;

    public int Width { get; }
    public int Height { get; }
    private readonly int _blocksX;
    private readonly List<T>?[]?[] _blocks;

    public SparseBuckets(int width, int height)
    {
        Width = Math.Max(1, width);
        Height = Math.Max(1, height);
        _blocksX = (Width + BlockMask) >> BlockShift;
        _blocks = new List<T>?[_blocksX * ((Height + BlockMask) >> BlockShift)][];
    }

    /// <summary>The list for square (x, y), or null if nothing was ever filed there (or it is off the grid).</summary>
    public List<T>? Get(int x, int y)
    {
        if ((uint)x >= (uint)Width || (uint)y >= (uint)Height) return null;
        var block = _blocks[(y >> BlockShift) * _blocksX + (x >> BlockShift)];
        return block?[((y & BlockMask) << BlockShift) | (x & BlockMask)];
    }

    /// <summary>The list for square (x, y), made if needed. (x, y) must be on the grid.</summary>
    public List<T> GetOrAdd(int x, int y)
    {
        ref var block = ref _blocks[(y >> BlockShift) * _blocksX + (x >> BlockShift)];
        block ??= new List<T>?[BlockSize * BlockSize];
        return block[((y & BlockMask) << BlockShift) | (x & BlockMask)] ??= new List<T>();
    }

    /// <summary>File an item in every square of the rectangle (inclusive, clipped to the grid).</summary>
    public void AddRect(T item, int x0, int y0, int x1, int y1)
    {
        x0 = Math.Max(0, x0); y0 = Math.Max(0, y0);
        x1 = Math.Min(Width - 1, x1); y1 = Math.Min(Height - 1, y1);
        for (int y = y0; y <= y1; y++)
        for (int x = x0; x <= x1; x++)
            GetOrAdd(x, y).Add(item);
    }

    /// <summary>Blocks allocated so far (for the memory checks).</summary>
    public int AllocatedBlocks { get { int n = 0; foreach (var b in _blocks) if (b != null) n++; return n; } }
}
