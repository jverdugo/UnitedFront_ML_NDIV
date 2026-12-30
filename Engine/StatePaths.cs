using System.Text.RegularExpressions;

static class StatePaths {
    // UF_STATE is chosen by the operator, never by a client or a scenario.
    public static string Root(string value){
        if(string.IsNullOrWhiteSpace(value)||!Path.IsPathFullyQualified(value)||
           value.Any(char.IsControl)||value.StartsWith(@"\\")||value.StartsWith("//"))
            throw new InvalidDataException("UF_STATE must be an absolute local directory.");
        var root=Path.TrimEndingDirectorySeparator(Path.GetFullPath(value));
        if(root==Path.GetPathRoot(root)||File.Exists(root))
            throw new InvalidDataException("Use a dedicated state directory.");
        RejectLinks(root);
        return root;
    }
    public static string Under(string root,params string[] parts){
        var prefix=Path.TrimEndingDirectorySeparator(Path.GetFullPath(root))+Path.DirectorySeparatorChar;
        var path=prefix;
        foreach(var part in parts){
            if(!Regex.IsMatch(part,@"\A[\w-][\w .-]*[\w-]\z|\A[\w-]\z")||
               (OperatingSystem.IsWindows()&&Regex.IsMatch(part,@"\A(CON|NUL|AUX|PRN|COM\d|LPT\d)(\.|\z)",RegexOptions.IgnoreCase)))
                throw new InvalidDataException("Invalid state filename.");
            path=Path.GetFullPath(Path.Combine(path,part));
            if(!path.StartsWith(prefix,StringComparison.Ordinal))throw new InvalidDataException("Outside state directory.");
        }
        RejectLinks(path);
        return path;
    }
    public static void RejectLinks(string file){
        for(string? current=file;!string.IsNullOrEmpty(current);current=Path.GetDirectoryName(current)){
            if(new FileInfo(current).LinkTarget!=null)throw new InvalidDataException("Linked state paths are not supported.");
        }
    }
}
