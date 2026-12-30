namespace Toykhan.Tugra;

/// <summary>How the characters of a segment are written as bits.</summary>
internal enum QrMode
{
    /// <summary>The digits 0 to 9, three in ten bits.</summary>
    Numeric,

    /// <summary>The digits, the capital letters A to Z and the characters space $ % * + - . / :, two in eleven bits.</summary>
    Alphanumeric,

    /// <summary>Any byte, in eight bits.</summary>
    Byte,
}
