using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace IrajeInsight.Api.Services.Intelligence;

// Conservative, full-input rewrites. Unknown/qualified questions go intact to the planner.
public static class QuestionInterpreter
{
    private static readonly string[] Months = CultureInfo.InvariantCulture.DateTimeFormat.MonthNames.Take(12).Select(x => x.ToLowerInvariant()).ToArray();
    private static readonly string Month = string.Join("|", Months.Concat(Months.Select(x => x[..3])).Append("sept").Distinct().OrderByDescending(x=>x.Length));
    private static readonly string Period = $@"(?:today|yesterday|(?:{Month})(?: \d{{4}})?|\d{{1,2}} (?:{Month}) \d{{4}}|\d{{4}}-(?:0[1-9]|1[0-2]))";
    // Only applied to whole-input analytics grammar, never to identifiers or document text.
    private static readonly Dictionary<string,string> Corrections = new(StringComparer.Ordinal)
    {
        ["emplyee"]="employee", ["employe"]="employee", ["employess"]="employees", ["emplyees"]="employees",
        ["actve"]="active", ["inactve"]="inactive", ["totl"]="total", ["succesful"]="successful",
        ["successfull"]="successful", ["unsuccesful"]="failed", ["unsuccessful"]="failed", ["logn"]="login",
        ["logns"]="logins", ["faild"]="failed", ["securty"]="security", ["sessons"]="sessions", ["departmnts"]="departments"
    };
    private static readonly string Status = @"(?:failed|faild|fail|failure|successful|success)";
    private static readonly string Login = @"(?:login|logins|log in|logins? attempts?|logins? events?)";
    private static readonly string Count = @"(?:count|cnt|total|number)";
    private static string Clean(string q) => Regex.Replace(q.Trim(), @"\s+", " ").TrimEnd('?', '.', '!').TrimEnd().ToLowerInvariant();
    private static Match Match(string q, string pattern) => Regex.Match(q, @"\A(?:"+pattern+@")\z", RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(100));
    private static string FullMonth(string token) => Months.FirstOrDefault(m=>m==token || m[..3]==token || token=="sept" && m=="september") ?? token;
    private static string? DateSuffix(string value, Snapshot? snapshot)
    {
        if(value.Length==0) return "";
        if(value=="today") return " today";
        if(value=="yesterday") return snapshot is null ? null : " on "+snapshot.Cutoff.AddTicks(-1).Date.AddDays(-1).ToString("d MMMM yyyy",CultureInfo.InvariantCulture);
        if(DateTime.TryParseExact(value,"yyyy-MM",CultureInfo.InvariantCulture,DateTimeStyles.None,out var iso)) return " in "+iso.ToString("MMMM yyyy",CultureInfo.InvariantCulture);
        var pieces=value.Split(' ');
        if(pieces.Length==3 && int.TryParse(pieces[0],out _)) return " on "+pieces[0]+" "+FullMonth(pieces[1])+" "+pieces[2];
        if(pieces.Length==1 && snapshot is null) return null;
        if(pieces.Length==1 && snapshot!.Start.Year != snapshot.Cutoff.AddTicks(-1).Year) return null;
        return " in "+FullMonth(pieces[0])+" "+(pieces.Length==2?pieces[1]:snapshot!.Cutoff.AddTicks(-1).Year.ToString(CultureInfo.InvariantCulture));
    }
    private static string LoginQuestion(string status, string suffix) => "How many "+(status.Length==0?"":status.StartsWith("fail",StringComparison.Ordinal)?"failed ":"successful ")+"login attempts"+(suffix.Length==0?" are in the entire dataset":" occurred"+suffix)+"?";
    public static string Interpret(string original, string? previous, Snapshot? snapshot)
    {
        string q=Clean(original.Normalize(NormalizationForm.FormC));
        // A bounded lexicon for Hindi/Marathi count expressions, not arbitrary translation.
        // Full matches ensure unsupported qualifiers are preserved and inactive is never read as active.
        var localHead=Match(q,@"(?:(?:कुल|एकूण) )?(?:(?<s>सक्रिय|निष्क्रिय) )?कर्मचारी (?:कितने हैं|कितने है|किती आहेत|किती आहे)");
        if(localHead.Success) return "How many "+(localHead.Groups["s"].Value switch { "सक्रिय"=>"active ", "निष्क्रिय"=>"inactive ", _=>"" })+"employees are there?";
        if(Match(q,@"(?:कितने विभाग हैं|कितने विभाग है|विभाग किती आहेत|एकूण विभाग किती आहेत)").Success) return "How many departments are there?";
        var localLogin=Match(q,@"(?<d>आज|कल|काल) (?:कितने|किती) (?:(?<s>सफल|असफल|यशस्वी|अयशस्वी) )?लॉगिन(?: प्रयास| प्रयत्न)? (?:हुए|हुआ|झाले)");
        // Hindi कल can mean yesterday or tomorrow; do not resolve it without context.
        if(localLogin.Success && localLogin.Groups["d"].Value!="कल" && DateSuffix(localLogin.Groups["d"].Value=="आज"?"today":"yesterday",snapshot) is string localSuffix)
            return LoginQuestion(localLogin.Groups["s"].Value switch { "सफल" or "यशस्वी"=>"successful", "असफल" or "अयशस्वी"=>"failed", _=>"" },localSuffix);
        if(Match(q,@"(?:कुल सुरक्षा घटनाएं कितनी हैं|कुल सुरक्षा घटनाएँ कितनी हैं|एकूण सुरक्षा घटना किती आहेत)").Success) return "How many security events are in the entire dataset?";
        if(Match(q,@"(?:एकूण प्रवेश सत्रे किती आहेत|कुल एक्सेस सत्र कितने हैं)").Success) return "How many access sessions are in the entire dataset?";
        string corrected=Regex.Replace(q,@"\b[a-z]+\b",m=>Corrections.TryGetValue(m.Value,out var value)?value:m.Value);
        // Corrections are discarded unless an entire supported grammar matches below.
        q=corrected;
        // Only explicitly supported follow-ups are resolved; client context is untrusted input.
        if(!string.IsNullOrWhiteSpace(previous) && previous.Length<=2000)
        {
            string p=Clean(previous);
            if(Match(p,@"how many (?:(?:active|inactive) )?employees are there").Success && Match(q,@"(?:and )?(?:active|inactive)(?: only| employees)?").Success)
                return "How many "+(q.Contains("inactive",StringComparison.Ordinal)?"inactive":"active")+" employees are there?";
            var prior=Match(p,$@"how many (?:(?<s>failed|successful) )?login attempts(?: occurred (?:(?:in|on) )?(?<d>{Period})| are in the entire dataset)");
            var date=Match(q,$@"(?:and |what about |for |in )?(?<d>{Period})");
            if(prior.Success && date.Success && DateSuffix(date.Groups["d"].Value,snapshot) is string suffix)
                return LoginQuestion(prior.Groups["s"].Value,suffix);
            var status=Match(q,$@"(?:and )?(?<s>{Status})(?: only| logins?)?");
            if(prior.Success && status.Success && DateSuffix(prior.Groups["d"].Value,snapshot) is string oldSuffix)
                return LoginQuestion(status.Groups["s"].Value,oldSuffix);
        }
        // No global typo replacement: IDs, names, qualifiers and negations must not be altered.
        var head=Match(q,@"(?:(?:total|all) )?(?:(?<s>active|inactive) )?(?:employees?|employe|staff(?: members)?|emp|personnel|workforce)(?: (?:count|cnt|cont|headcount|strength))?");
        if(!head.Success) head=Match(q,@"(?:how (?:many|much) (?:total )?|tell me (?:the )?total )(?:employees|staff|emp|personnel)(?: (?:we have|do we have|are there))?");
        if(!head.Success) head=Match(q,@"(?:(?<s>active|inactive) )?(?:employees?|emp|staff) (?:kitne|kitney|kitne hai|kitne hain|kitne he|kiti|kiti aahet)");
        if(head.Success && Match(q,@"employees?|employe|staff(?: members)?|emp|personnel|workforce").Success) return original.Trim();
        if(head.Success) return "How many "+(head.Groups["s"].Value.Length==0?"":head.Groups["s"].Value+" ")+"employees are there?";
        var login=Match(q,$@"(?:(?:how many|{Count}) )?(?:(?<s>{Status}) )?{Login}(?: {Count})?(?: (?:occurred|were|are))?(?: (?:(?:in|on|during|for) )?(?<d>{Period}))?");
        if(!login.Success) login=Match(q,$@"(?<d>{Period}) (?:(?<s>{Status}) )?{Login}(?: {Count})?");
        if(!login.Success) login=Match(q,$@"{Login} (?<s>{Status})(?: {Count})?(?: (?<d>{Period}))?");
        if(login.Success && Match(q,Login).Success) return original.Trim();
        if(login.Success && DateSuffix(login.Groups["d"].Value,snapshot) is string loginSuffix) return LoginQuestion(login.Groups["s"].Value,loginSuffix);
        var mixedLogin=Match(q,$@"(?<d>{Period}) (?:mein|me) (?<s>{Status}) {Login} (?:kitne|kitne hue|kitne huye)");
        if(mixedLogin.Success && DateSuffix(mixedLogin.Groups["d"].Value,snapshot) is string mixedSuffix) return LoginQuestion(mixedLogin.Groups["s"].Value,mixedSuffix);
        const string facts=@"(?:(?:low|medium|high|critical) (?:security )?events?|security events?|access sessions?)";
        var events=Match(q,$@"(?<d>{Period}|\d{{4}}) (?<f>{facts})(?: {Count})?");
        if(!events.Success) events=Match(q,$@"(?:{Count} )?(?<f>{facts})(?: {Count})? (?<d>{Period}|\d{{4}})");
        if(events.Success)
        {
            string fact=Regex.Replace(events.Groups["f"].Value,@"(?<!security )\bevents?\z","security events");
            if(fact=="access session") fact="access sessions";
            if(fact.EndsWith("security event",StringComparison.Ordinal)) fact+="s";
            string date=events.Groups["d"].Value;
            string? suffix=Regex.IsMatch(date,@"\A\d{4}\z")?" in "+date:DateSuffix(date,snapshot);
            if(suffix is not null) return "How many "+fact+" occurred"+suffix+"?";
        }
        var master=Match(q,@"(?:total |number of )?(?<f>departments?|dept|resources?)(?: count| cnt)?");
        if(master.Success && !Match(q,@"departments?|dept|resources?").Success) return "How many "+(master.Groups["f"].Value.StartsWith("res")?"resources":"departments")+" are there?";
        // Metadata-aware report shorthand. Keep explicit dates and types intact.
        var report=Match(q,$@"(?:give(?: me)? |show(?: me)? |find |open |download )?(?<p>(?:{Month})(?: \d{{4}})?|\d{{4}}-\d{{2}}) (?<t>login(?: and)? access|login|access|security|excel|pdf)(?: report)?(?: (?<k>pdf|excel|xlsx))?");
        if(!report.Success) report=Match(q,$@"(?:give(?: me)? |show(?: me)? |find |open |download )?(?<t>login(?: and)? access|login|access|security|excel|pdf)(?: report)? (?:for |in )?(?<p>(?:{Month})(?: \d{{4}})?|\d{{4}}-\d{{2}})(?: (?<k>pdf|excel|xlsx))?");
        if(report.Success)
        {
            var parts=report.Groups["p"].Value.Split(' '); parts[0]=FullMonth(parts[0]);
            return "Find the "+string.Join(' ',parts)+" "+report.Groups["t"].Value+" report"+(report.Groups["k"].Value.Length==0?"":" "+report.Groups["k"].Value)+".";
        }
        if(Match(q,@"(?:mfa|password)(?: rules| policy| policies)?").Success) return "What is the "+(q.StartsWith("mfa")?"MFA":"password")+" policy?";
        if(Match(q,@"(?:after[- ]hours)(?: access)? (?:rules|policy|policies)").Success) return "Explain the after-hours access policy.";
        return original.Trim();
    }
}
