namespace QuantForge.Application;

/// <summary>Filtre deux axes voisins sans matérialiser le produit ni les couples rejetés.</summary>
internal sealed class AxisComparison
{
    private readonly decimal[] _left;
    private readonly decimal[] _right;
    private readonly string _operator;
    private readonly long _stride;
    private readonly long[] _prefix;
    private readonly bool _ordered;

    public long RawPairs => (long)_left.Length * _right.Length;
    public long ValidPairs => _prefix[^1];

    public AxisComparison(
        decimal[] left,
        decimal[] right,
        string comparison,
        long stride
    ) {
        _left = left;
        _right = right;
        _operator = comparison;
        _stride = stride;
        var sorted = right.Order().ToArray();
        _ordered = right.SequenceEqual(sorted);
        _prefix = new long[left.Length + 1];
        for (var i = 0; i < left.Length; i++)
        {
            var boundary = Array.BinarySearch(sorted, left[i]);
            var position = boundary < 0 ? ~boundary : boundary;
            var equal = boundary < 0 ? 0 : 1;
            var count = comparison switch
            {
                "<" => right.Length - position - equal,
                "<=" => right.Length - position,
                ">" => position,
                ">=" => position + equal,
                _ => throw new InvalidDataException("Comparaison attendue parmi <, <=, >, >=.")
            };
            _prefix[i + 1] = _prefix[i] + count;
        }
        if (ValidPairs == 0) throw new InvalidDataException("La contrainte élimine tous les couples.");
    }

    private bool Accept(int i, int j) => _operator switch
    {
        "<" => _left[i] < _right[j],
        "<=" => _left[i] <= _right[j],
        ">" => _left[i] > _right[j],
        _ => _left[i] >= _right[j]
    };

    // Les exclusions explicites utilisent les rangs après filtrage de la contrainte.
    public long Filter(long raw)
    {
        var pair = raw / _stride % RawPairs;
        var i = (int)(pair / _right.Length);
        var j = (int)(pair % _right.Length);
        if (!Accept(i, j)) throw new InvalidDataException("Couple déjà écarté par la contrainte.");
        var before = 0;
        for (var k = 0; k < j; k++) if (Accept(i, k)) before++;
        return (raw / _stride / RawPairs * ValidPairs + _prefix[i] + before) * _stride + raw % _stride;
    }

    public long Expand(long rank)
    {
        var pair = rank / _stride % ValidPairs;
        int i = 0, end = _left.Length;
        while (i + 1 < end)
        {
            var mid = (i + end) / 2;
            if (_prefix[mid] <= pair) i = mid;
            else end = mid;
        }
        var offset = (int)(pair - _prefix[i]);
        int j = 0;
        if (_ordered)
        {
            j = offset;
            if (_operator is "<" or "<=") j += _right.Length - (int)(_prefix[i + 1] - _prefix[i]);
        }
        else
        {
            // Les listes explicites conservent leur ordre, même si elles ne sont pas triées.
            while (!Accept(i, j) || offset-- > 0) j++;
        }
        return (rank / _stride / ValidPairs * RawPairs + (long)i * _right.Length + j) * _stride + rank % _stride;
    }
}
