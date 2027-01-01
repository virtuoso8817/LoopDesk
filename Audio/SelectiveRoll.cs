namespace LoopDesk.Audio;

public enum RollPart { Unassigned, Chord, Melody }
public enum RegenMode { Both, Melody, Chords, Selection }

public static class SelectiveRoll
{
    // Generated rolled and pulsed chords belong to one harmonic slot.
    // Unlabelled and user-marked chords group by exact onset.
    private static (int,int) Group(RollNote n) {
        int width=n.ChordSpan is 960 or 1920 ? n.ChordSpan : 1;
        return (width,n.Tick/width);
    }

    public static RollNote[] Label(RollNote[] notes,IEnumerable<int> selection,RollPart part){
        var indices=selection.ToHashSet();
        if(indices.Count==0)throw new ArgumentException("Select notes first. Hold Shift and drag a box around them.");
        return notes.Select((n,i)=>indices.Contains(i)&&!n.ChordLocked
            ? n with {Part=part,ChordSpan=0} : n).ToArray();
    }

    public static RollNote[] Toggle(RollNote[] notes,IEnumerable<int> selection){
        var groups=selection.Select(i=>notes[i]).Where(n=>n.Part!=RollPart.Melody).Select(Group).ToHashSet();
        if(groups.Count==0)throw new ArgumentException("Select a chord note. Melody notes cannot lock a chord.");
        bool Target(RollNote n)=>n.Part!=RollPart.Melody && groups.Contains(Group(n));
        bool turnOn=notes.Any(n=>Target(n)&&!n.ChordLocked);
        return notes.Select(n=>Target(n)?n with{Part=RollPart.Chord,ChordLocked=turnOn}:n).ToArray();
    }

    public static RollNote[] Merge(RollNote[] source,RollNote[] draft,int bars,int first,int last,
        RegenMode mode,int root,int scale,IEnumerable<int> selected,int seed,CancellationToken cancel=default){
        cancel.ThrowIfCancellationRequested();
        if(bars is <1 or >256 || first<1 || first>last || last>bars)
            throw new ArgumentException("Choose a start and end bar inside the current roll.");
        if(scale==0)scale=1;
        int left=(first-1)*RollScore.Bar,right=last*RollScore.Bar;
        bool Inside(RollNote n)=>n.Tick>=left && n.End<=right;
        int span=bars==1?RollScore.Bar/2:RollScore.Bar;
        var frozen=new HashSet<int>();
        foreach(var n in source.Where(n=>n.ChordLocked || (n.Part==RollPart.Chord&&!Inside(n)))){
            for(int pos=Math.Max(left,n.Tick)/span;pos*span<Math.Min(right,n.End);pos++)frozen.Add(pos);
        }

        if(mode==RegenMode.Selection){
            var chosen=selected.ToHashSet();
            if(chosen.Count==0)throw new ArgumentException("Select notes on the grid first. Shift-drag selects a group.");
            var result=(RollNote[])source.Clone();
            var occupied=Enumerable.Range(0,128).Select(_=>new HashSet<int>()).ToArray();
            for(int j=0;j<result.Length;j++) occupied[result[j].Key].Add(j);
            var random=new Random(seed);
            foreach(int index in chosen.OrderBy(i=>i)){
                cancel.ThrowIfCancellationRequested();
                var note=result[index];
                if(note.ChordLocked||!Inside(note))continue;
                int direction=random.Next(2)==0?-1:1;
                for(int attempt=0;attempt<24;attempt++){
                    int key=note.Key+direction*(attempt%2==0?1:-1)*(attempt/2+1);
                    if(key<0||key>127||!RollScore.InScale(key,root,scale))continue;
                    if(occupied[key].Any(j=>result[j].Tick<note.End && result[j].End>note.Tick))continue;
                    occupied[note.Key].Remove(index);occupied[key].Add(index);
                    result[index]=note with {Key=key};break;
                }
            }
            return result;
        }

        bool Preserve(RollNote n){
            if(!Inside(n)||n.ChordLocked)return true;
            if(mode==RegenMode.Melody)return n.Part!=RollPart.Melody;
            if(n.Part==RollPart.Chord&&frozen.Contains(n.Tick/span))return true;
            return mode==RegenMode.Chords && n.Part!=RollPart.Chord;
        }
        var kept=source.Where(Preserve).ToList();
        var incoming=draft.Where(Inside).ToArray();
        var byPitch=kept.ToLookup(n=>n.Key);
        bool Free(RollNote n,int key)=>!byPitch[key].Any(p=>p.Tick<n.End && p.End>n.Tick);
        if(mode!=RegenMode.Melody){
            foreach(var n in incoming.Where(n=>n.Part==RollPart.Chord && !frozen.Contains(n.Tick/span)))
                if(Free(n,n.Key))kept.Add(n);
        }
        if(mode!=RegenMode.Chords){
            // Anchor strong beats to the harmony actually kept in this take.
            var guide=kept.Where(n=>n.Part!=RollPart.Melody && n.Tick<right && n.End>left).ToArray();
            var activeGuide=new List<RollNote>();
            Array.Sort(guide,(a,b)=>a.Tick.CompareTo(b.Tick));
            int cursor=0;
            var outside=kept.Where(n=>n.Part==RollPart.Melody && !Inside(n)).ToArray();
            byPitch=kept.ToLookup(n=>n.Key);
            foreach(var n in incoming.Where(n=>n.Part==RollPart.Melody).OrderBy(n=>n.Tick)){
                cancel.ThrowIfCancellationRequested();
                while(cursor<guide.Length && guide[cursor].Tick<n.Tick+210)activeGuide.Add(guide[cursor++]);
                activeGuide.RemoveAll(p=>p.End<=n.Tick);
                if(outside.Any(p=>p.Tick<n.End && p.End>n.Tick))continue;
                var pitches=activeGuide.Select(p=>p.Key%12).ToHashSet();
                var keys=Enumerable.Range(Math.Max(0,n.Key-12),Math.Min(127,n.Key+12)-Math.Max(0,n.Key-12)+1)
                    .Where(k=>RollScore.InScale(k,root,scale)&&Free(n,k));
                int pitch=keys.OrderBy(k=>Math.Abs(n.Key-k)+(n.Tick%960==0&&pitches.Count>0&&!pitches.Contains(k%12)?16:0))
                    .DefaultIfEmpty(-1).First();
                if(pitch>=0)kept.Add(n with{Key=pitch});
            }
        }
        if(kept.Count>16000)throw new ArgumentException("Too many notes. Try a shorter range.");
        return kept.OrderBy(n=>n.Tick).ToArray();
    }
}