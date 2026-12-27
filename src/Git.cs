using LibGit2Sharp;

namespace TwilightStudEo;

// GitHub mods, with the same library OpenKH uses (its own copy in OpenKH's Apps folder), so both see the same git copy.
static class Git
{
    static FetchOptions Options(Action<string> say) => new() { OnTransferProgress = p => { say?.Invoke($"Downloading: {(p.TotalObjects == 0 ? 0 : 100 * p.ReceivedObjects / p.TotalObjects)}% ({p.ReceivedBytes / 1048576} MB)"); return true; } };

    public static void Clone(string url, string dir, string branch, Action<string> say)
    {
        var o = new CloneOptions { RecurseSubmodules = true, BranchName = branch };
        o.FetchOptions.OnTransferProgress = Options(say).OnTransferProgress;
        try { Repository.Clone(url, dir, o); } catch (LibGit2SharpException e) { throw new Stop("The download didn't work, nothing was installed: " + e.Message); }
    }

    static void Fetch(Repository r, Action<string> say)
    {
        var remote = r.Network.Remotes["origin"] ?? throw new Stop("This mod doesn't know where it came from, so it can't be updated.");
        try { Commands.Fetch(r, remote.Name, remote.FetchRefSpecs.Select(x => x.Specification), Options(say), null); } catch (LibGit2SharpException e) { throw new Stop("Can't reach GitHub right now: " + e.Message); }
    }

    public static List<string> News(string dir, Action<string> say)
    {
        using var r = new Repository(dir);
        if (r.Info.IsHeadDetached || r.Head.TrackedBranch == null) throw new Stop("This mod is fixed to one version on purpose, so there's nothing to update.");
        Fetch(r, say);
        return r.Commits.QueryBy(new CommitFilter { IncludeReachableFrom = r.Head.TrackedBranch.Tip, ExcludeReachableFrom = r.Head.Tip }).Take(50).Select(c => $"{c.Committer.When.LocalDateTime:MMM d}: {c.MessageShort}").ToList();
    }

    public static bool Changed(string dir) { using var r = new Repository(dir); return r.RetrieveStatus(new StatusOptions { IncludeIgnored = false }).IsDirty; }
    public static string Commit(string dir) { using var r = new Repository(dir); return r.Head.Tip.Sha[..7]; }

    // To the newest version, the way OpenKH does it (fetch, then a hard reset), and the mod's submodules along with it.
    public static void Update(string dir, Action<string> say)
    {
        using var r = new Repository(dir);
        if (r.Info.IsHeadDetached || r.Head.TrackedBranch == null) throw new Stop("This mod is fixed to one version on purpose, so there's nothing to update.");
        Fetch(r, say); say?.Invoke("Putting the new files in...");
        r.Reset(ResetMode.Hard, r.Head.TrackedBranch.Tip, new CheckoutOptions { CheckoutModifiers = CheckoutModifiers.Force });
        foreach (var s in r.Submodules) r.Submodules.Update(s.Name, new SubmoduleUpdateOptions { Init = true });
    }
}
