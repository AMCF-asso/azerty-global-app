namespace AZERTYGlobal;

internal enum LessonCharacterState
{
    Pending,
    Current,
    Correct,
    Wrong
}

internal readonly record struct LessonCharacterSnapshot(char Expected, LessonCharacterState State);
internal readonly record struct LessonTypedCharacterSnapshot(char Actual, LessonCharacterState State);

internal readonly record struct LessonInputResult(
    bool Accepted,
    bool WasError,
    char? Expected,
    char? Actual,
    bool LineCompleted,
    bool ExerciseCompleted);

internal sealed class LessonAttemptStats
{
    private readonly Func<DateTimeOffset> _clock;
    private readonly Func<TimeSpan> _elapsedClock;
    private DateTimeOffset? _startedAt;
    private TimeSpan? _startedElapsed;
    private TimeSpan? _completedElapsed;
    private readonly Dictionary<char, int> _errorCountsByExpected = new();
    private readonly Dictionary<char, int> _attemptCountsByExpected = new();

    /// <param name="clock">Heure murale : date de début de l'essai (<see cref="StartedAt"/>).</param>
    /// <param name="elapsedClock">Horloge des durées (audit temps et horloge, TH-01) : par défaut
    /// <see cref="MonotonicClock"/>, hors veille et insensible à l'heure de Windows. Une heure qui
    /// recule pendant l'exercice ne raccourcit plus sa durée, donc ne gonfle plus la vitesse ni le
    /// record. Un test qui n'injecte que l'heure murale y lit aussi ses durées.</param>
    public LessonAttemptStats(Func<DateTimeOffset>? clock = null, Func<TimeSpan>? elapsedClock = null)
    {
        _clock = clock ?? (() => DateTimeOffset.UtcNow);
        _elapsedClock = elapsedClock
            ?? (clock is null ? MonotonicClock.Now : () => clock() - DateTimeOffset.UnixEpoch);
    }

    public int ProductiveKeystrokes { get; private set; }
    public int CorrectKeystrokes { get; private set; }
    public int ErrorCount { get; private set; }
    public int BackspaceCount { get; private set; }
    public int HintCount { get; private set; }
    public DateTimeOffset? StartedAt => _startedAt;

    /// <param name="tolerated">Frappe acceptée par <see cref="TypingTolerance"/> à la place du
    /// caractère attendu : juste pour la précision, mais comptée en faute pour le caractère
    /// attendu, que la progression par geste ramène alors dans la Révision du jour.</param>
    public void RecordChar(char actual, char? expected, bool tolerated = false)
    {
        if (!_startedElapsed.HasValue)
        {
            _startedAt = _clock();
            _startedElapsed = _elapsedClock();
        }
        ProductiveKeystrokes++;
        if (expected.HasValue)
        {
            _attemptCountsByExpected[expected.Value] =
                _attemptCountsByExpected.TryGetValue(expected.Value, out int attempts) ? attempts + 1 : 1;
        }
        if (expected.HasValue && actual == expected.Value)
        {
            CorrectKeystrokes++;
            return;
        }

        if (tolerated && expected.HasValue)
            CorrectKeystrokes++;
        else
            ErrorCount++;
        if (expected.HasValue)
        {
            _errorCountsByExpected[expected.Value] =
                _errorCountsByExpected.TryGetValue(expected.Value, out int count) ? count + 1 : 1;
        }
    }

    public void RecordBackspace()
    {
        BackspaceCount++;
    }

    public void RecordHint()
    {
        HintCount++;
    }

    public void Complete()
    {
        _completedElapsed ??= _elapsedClock();
    }

    public double ElapsedSeconds
    {
        get
        {
            if (!_startedElapsed.HasValue) return 0;
            var end = _completedElapsed ?? _elapsedClock();
            return Math.Max(0, (end - _startedElapsed.Value).TotalSeconds);
        }
    }

    public int? Wpm
    {
        get
        {
            double elapsedMinutes = ElapsedSeconds / 60d;
            if (ProductiveKeystrokes < 10 || elapsedMinutes <= 0) return null;
            return (int)Math.Round((ProductiveKeystrokes / 5d) / elapsedMinutes);
        }
    }

    public int? AccuracyPercent
    {
        get
        {
            if (ProductiveKeystrokes <= 0) return null;
            return (int)Math.Round(100d * CorrectKeystrokes / ProductiveKeystrokes);
        }
    }

    /// <summary>Par caractère attendu : frappes reçues à sa place, et fautes parmi elles.
    /// Lu par la progression par geste à la fin de l'exercice.</summary>
    public IEnumerable<(char Expected, int Attempts, int Errors)> GetCharacterCounts()
    {
        foreach (var (expected, attempts) in _attemptCountsByExpected)
            yield return (expected, attempts, _errorCountsByExpected.TryGetValue(expected, out int errors) ? errors : 0);
    }

    public IReadOnlyList<char> GetHardestCharacters(int maxCount)
    {
        return _errorCountsByExpected
            .OrderByDescending(pair => pair.Value)
            .ThenBy(pair => pair.Key)
            .Take(maxCount)
            .Select(pair => pair.Key)
            .ToArray();
    }
}

internal sealed class LessonTypingSession
{
    private readonly string[] _lines;
    private readonly Func<DateTimeOffset>? _clock;
    private readonly List<bool> _flexibleCorrectStates = new();
    private string _typedLine = "";
    private bool _strictCurrentWrong;
    private char? _strictWrongCharacter;

    public LessonTypingSession(LessonExercise exercise, Func<DateTimeOffset>? clock = null)
    {
        Exercise = exercise;
        Mode = exercise.TypingMode;
        IsTolerant = TypingTolerance.AppliesTo(exercise);
        _lines = exercise.Lines;
        _clock = clock;
        Stats = new LessonAttemptStats(_clock);
        ResetLineState();
    }

    public LessonExercise Exercise { get; }
    public LessonTypingMode Mode { get; }
    /// <summary>Exercice de découverte : espaces et apostrophe tolérées (<see cref="TypingTolerance"/>).</summary>
    public bool IsTolerant { get; }
    public LessonAttemptStats Stats { get; private set; }
    public int LineIndex { get; private set; }
    public int CursorPosition { get; private set; }
    public bool IsLineComplete { get; private set; }
    public bool IsExerciseComplete { get; private set; }
    public string CurrentLine => _lines[Math.Min(LineIndex, _lines.Length - 1)];
    public int TotalLines => _lines.Length;
    public bool NeedsBackspaceCorrection =>
        Mode != LessonTypingMode.Strict &&
        _typedLine.Length > 0 &&
        _flexibleCorrectStates.Count >= _typedLine.Length &&
        (!_flexibleCorrectStates[_typedLine.Length - 1]
            || (_typedLine.Length >= CurrentLine.Length && _typedLine != CurrentLine));

    public LessonInputResult TypeChar(char c)
    {
        if (IsExerciseComplete || IsLineComplete) return IgnoredResult();
        if (c == '\r' || c == '\n') return IgnoredResult();
        // Un caractère hors du plan de base (émoji, panneau Win+.) arrive en deux moitiés. Aucun
        // exercice n'en attend : il compte pour une seule frappe fausse, dans une seule case, que
        // Retour arrière efface d'un coup (audit 09/11, E16). La seconde moitié est ignorée.
        if (char.IsLowSurrogate(c)) return IgnoredResult();
        if (char.IsHighSurrogate(c)) c = '�';

        return Mode == LessonTypingMode.Strict ? TypeStrict(c) : TypeFlexible(c);
    }

    public LessonInputResult TypeCharAndAdvanceLine(char c)
    {
        var result = TypeChar(c);
        if (result.LineCompleted && !result.ExerciseCompleted)
            AdvanceCompletedLine();
        return result;
    }

    public LessonInputResult Backspace()
    {
        if (IsExerciseComplete || IsLineComplete) return IgnoredResult();
        if (Mode == LessonTypingMode.Strict) return IgnoredResult();
        if (_typedLine.Length == 0) return IgnoredResult();

        Stats.RecordBackspace();
        _typedLine = _typedLine[..^1];
        RecomputeFlexibleStates();
        CursorPosition = _typedLine.Length;
        return new LessonInputResult(true, false, null, null, false, false);
    }

    public void ResetExercise()
    {
        LineIndex = 0;
        CursorPosition = 0;
        IsLineComplete = false;
        IsExerciseComplete = false;
        _typedLine = "";
        _strictCurrentWrong = false;
        _strictWrongCharacter = null;
        Stats = new LessonAttemptStats(_clock);
        ResetLineState();
    }

    public bool AdvanceCompletedLine()
    {
        if (!IsLineComplete || IsExerciseComplete) return false;
        if (LineIndex >= _lines.Length - 1)
        {
            CompleteExercise();
            return true;
        }

        LineIndex++;
        CursorPosition = 0;
        IsLineComplete = false;
        _typedLine = "";
        _strictCurrentWrong = false;
        _strictWrongCharacter = null;
        ResetLineState();
        return true;
    }

    public char? GetNextExpectedCharacter()
    {
        if (IsExerciseComplete || IsLineComplete) return null;
        string line = CurrentLine;
        if (CursorPosition >= 0 && CursorPosition < line.Length)
            return line[CursorPosition];
        return null;
    }

    public void RecordHint()
    {
        Stats.RecordHint();
    }

    public IReadOnlyList<LessonCharacterSnapshot> GetCurrentLineSnapshot()
    {
        string line = CurrentLine;
        var result = new LessonCharacterSnapshot[line.Length];
        for (int i = 0; i < line.Length; i++)
        {
            LessonCharacterState state;
            if (Mode == LessonTypingMode.Strict)
            {
                if (i < CursorPosition) state = LessonCharacterState.Correct;
                else if (i == CursorPosition) state = _strictCurrentWrong ? LessonCharacterState.Wrong : LessonCharacterState.Current;
                else state = LessonCharacterState.Pending;
            }
            else
            {
                if (i < _typedLine.Length)
                    state = _flexibleCorrectStates.Count > i && _flexibleCorrectStates[i] ? LessonCharacterState.Correct : LessonCharacterState.Wrong;
                else if (i == _typedLine.Length)
                    state = LessonCharacterState.Current;
                else
                    state = LessonCharacterState.Pending;
            }

            result[i] = new LessonCharacterSnapshot(line[i], state);
        }

        return result;
    }

    public IReadOnlyList<LessonTypedCharacterSnapshot> GetTypedLineSnapshot()
    {
        if (Mode == LessonTypingMode.Strict)
        {
            string line = CurrentLine;
            int correctLength = Math.Min(CursorPosition, line.Length);
            var result = new List<LessonTypedCharacterSnapshot>(correctLength + (_strictWrongCharacter.HasValue ? 1 : 0));
            for (int i = 0; i < correctLength; i++)
                result.Add(new LessonTypedCharacterSnapshot(line[i], LessonCharacterState.Correct));
            if (_strictWrongCharacter.HasValue)
                result.Add(new LessonTypedCharacterSnapshot(_strictWrongCharacter.Value, LessonCharacterState.Wrong));
            return result;
        }

        var typed = new LessonTypedCharacterSnapshot[_typedLine.Length];
        for (int i = 0; i < _typedLine.Length; i++)
        {
            var state = _flexibleCorrectStates.Count > i && _flexibleCorrectStates[i]
                ? LessonCharacterState.Correct
                : LessonCharacterState.Wrong;
            typed[i] = new LessonTypedCharacterSnapshot(_typedLine[i], state);
        }
        return typed;
    }

    private LessonInputResult TypeStrict(char c)
    {
        string line = CurrentLine;
        if (CursorPosition >= line.Length) return IgnoredResult();
        char expected = line[CursorPosition];
        bool ok = Matches(c, expected);
        Stats.RecordChar(c, expected, tolerated: ok && c != expected);

        if (ok)
        {
            CursorPosition++;
            _strictCurrentWrong = false;
            _strictWrongCharacter = null;
            if (CursorPosition >= line.Length)
                return MarkLineComplete(expected, c, wasError: false);
            return new LessonInputResult(true, false, expected, c, false, false);
        }

        _strictCurrentWrong = true;
        _strictWrongCharacter = c;
        return new LessonInputResult(true, true, expected, c, false, false);
    }

    private LessonInputResult TypeFlexible(char c)
    {
        string line = CurrentLine;
        int pos = _typedLine.Length;
        char? expected = pos < line.Length ? line[pos] : null;
        bool ok = expected.HasValue && Matches(c, expected.Value);
        Stats.RecordChar(c, expected, tolerated: ok && c != expected);
        // Une frappe tolérée s'inscrit comme le caractère attendu : la ligne se termine, et
        // un retour arrière ne la repasse pas en faute.
        _typedLine += ok ? expected!.Value : c;
        _flexibleCorrectStates.Add(ok);
        CursorPosition = _typedLine.Length;

        if (_typedLine == line)
            return MarkLineComplete(expected, c, wasError: !ok);

        return new LessonInputResult(true, !ok, expected, c, false, false);
    }

    private LessonInputResult MarkLineComplete(char? expected, char actual, bool wasError)
    {
        IsLineComplete = true;
        bool exerciseCompleted = LineIndex >= _lines.Length - 1;
        if (exerciseCompleted)
            CompleteExercise();
        return new LessonInputResult(true, wasError, expected, actual, true, exerciseCompleted);
    }

    private void CompleteExercise()
    {
        IsExerciseComplete = true;
        IsLineComplete = true;
        Stats.Complete();
    }

    private void ResetLineState()
    {
        _typedLine = "";
        _strictCurrentWrong = false;
        _strictWrongCharacter = null;
        _flexibleCorrectStates.Clear();
    }

    private void RecomputeFlexibleStates()
    {
        _flexibleCorrectStates.Clear();
        string line = CurrentLine;
        for (int i = 0; i < _typedLine.Length; i++)
            _flexibleCorrectStates.Add(i < line.Length && _typedLine[i] == line[i]);
    }

    private bool Matches(char typed, char expected) =>
        IsTolerant ? TypingTolerance.Accepts(typed, expected) : typed == expected;

    private static LessonInputResult IgnoredResult() => new(false, false, null, null, false, false);
}
