#ifndef M3D_SPATIAL_HASH_INCLUDED
#define M3D_SPATIAL_HASH_INCLUDED

// XZ grid of the spatial hash (ADR-034 §2). Pushed by SpatialHashSet.PushParams.
float2 HashOrigin;
float2 HashSize;
float2 HashCellSize;
int2 HashRes;
int HashWrap;
int HashConditionalWrap;
uint HashCellCount;

// One add or subtract. Exact for a coordinate in [-res, 2*res).
int HashWrapAxis(int c, int res)
{
    if (HashConditionalWrap != 0)
    {
        if (c < 0)
        {
            c += res;
        }
        else if (c >= res)
        {
            c -= res;
        }

        return c;
    }

    return ((c % res) + res) % res;
}

int2 HashWrapCoord(int2 c)
{
    return int2(HashWrapAxis(c.x, HashRes.x), HashWrapAxis(c.y, HashRes.y));
}

int2 HashCellCoord(float2 xz)
{
    int2 c = (int2)floor((xz - HashOrigin) / HashCellSize);
    if (HashWrap != 0)
    {
        c = HashWrapCoord(c);
    }
    else
    {
        c = clamp(c, int2(0, 0), HashRes - 1);
    }

    return c;
}

// Shortest XZ offset on the torus. Wrap off returns d unchanged (ADR-038).
float2 MinImage(float2 d)
{
    if (HashWrap == 0)
    {
        return d;
    }

    return d - HashSize * round(d / HashSize);
}

// min() keeps a NaN/huge position inside the buffers.
uint HashCellIndex(int2 c)
{
    uint index = (uint)(c.y * HashRes.x + c.x);
    return min(index, HashCellCount - 1u);
}

#endif
