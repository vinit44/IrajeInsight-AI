using System.Text.Json;
using IrajeInsight.Api.Services.Intelligence;

var compiler = new QueryCompiler();
var snapshot = new Snapshot(new(2026, 7, 1), new(2026, 12, 3, 13, 0, 0), "Asia/Kolkata", true);
int passed = 0;
PlanningDecision Plan(string json) { using var document = JsonDocument.Parse(json); return compiler.Compile(document.RootElement, snapshot); }
void Assert(string name, bool ok) { if (!ok) throw new Exception("FAILED: " + name); Console.WriteLine("PASS: " + name); passed++; }
void Reject(string name, string json) { try { Plan(json); } catch (JsonException) { Assert(name, true); return; } throw new Exception("FAILED: " + name); }
const string valid = """
{"intent":"query","dataset":"login_logs","dimensions":[],"measures":[{"op":"count_distinct","field":"employee.id"}],"filters":[{"field":"login.status","op":"eq","value":"Success"}],"period":{"start":"2026-12-03","end":"2026-12-04"},"order":[],"limit":100}
""";
var q = Plan(valid).Query!;
Assert("distinct employees, not login rows", q.Sql.Contains("COUNT(DISTINCT e.employee_id)"));
Assert("date clipping", q.PartialCoverage && q.EffectiveEnd == snapshot.Cutoff);
Assert("date and status parameters", q.Parameters.Count == 3 && q.Parameters.Any(p => Equals(p.Value, "Success")));
Assert("query row cap", q.Sql.EndsWith("LIMIT 101"));
Assert("outside coverage no query", Plan(valid.Replace("2026-12-03", "2027-01-01").Replace("2026-12-04", "2027-02-01")).Query is { NoCoverage: true, Sql: "" });
var injection = Plan(valid.Replace("login.status", "employee.name").Replace("Success", "x' OR 1=1; DROP TABLE employees; --")).Query!;
Assert("injection treated as parameter", !injection.Sql.Contains("DROP") && injection.Parameters.Any(p => p.Value.ToString()!.Contains("DROP")));
Reject("arbitrary table", valid.Replace("login_logs", "mysql.user"));
Reject("arbitrary column", valid.Replace("employee.id", "employee.email"));
Reject("raw SQL extra key", valid.Replace("\"limit\":100", "\"limit\":100,\"sql\":\"DROP TABLE employees\""));
Reject("duplicate JSON key", valid.Replace("\"limit\":100", "\"limit\":100,\"limit\":1"));
Reject("oversized limit", valid.Replace("\"limit\":100", "\"limit\":1000"));
Reject("invalid date", valid.Replace("2026-12-03", "2026-02-31"));
Reject("invalid filter operator", valid.Replace("\"eq\"", "\"raw_sql\""));
Reject("invalid filter type", valid.Replace("\"Success\"", "123"));
Reject("invalid order", valid.Replace("\"order\":[]", "\"order\":[{\"column\":99,\"direction\":\"desc\"}]"));
Reject("invalid aggregate on ID", valid.Replace("count_distinct", "sum"));
Assert("clarification", Plan("""{"intent":"clarify","message":"Which metric?"}""").Intent == "clarify");
Assert("unsupported no query", Plan("""{"intent":"unsupported","message":"No salary data."}""").Query is null);
Assert("document no query", Plan("""{"intent":"document","message":"Needs a document."}""").Query is null);
var rank = Plan("""
{"intent":"query","dataset":"access_sessions","dimensions":["employee.id","employee.name"],"measures":[{"op":"count"}],"filters":[{"field":"resource.sensitivity","op":"eq","value":"High"},{"field":"access.after_hours","op":"eq","value":1}],"period":null,"order":[{"column":2,"direction":"desc"}],"limit":10}
""").Query!;
Assert("ranking with stable tie break", rank.Sql.Contains("ORDER BY c2 DESC, c0 ASC, c1 ASC LIMIT 11"));
Assert("after-hours rule", rank.Sql.Contains("WEEKDAY(a.start_time) >= 5") && rank.Sql.Contains("HOUR(a.start_time) >= 18"));
var rate = Plan("""
{"intent":"query","dataset":"login_logs","dimensions":[],"measures":[{"op":"percent_eq","field":"login.status","value":"Success"}],"filters":[],"period":null,"order":[],"limit":100}
""").Query!;
Assert("percentage denominator", rate.Sql.Contains("NULLIF(COUNT(*), 0)") && rate.Columns[0].Type == "percent");
// Deterministic headcount rules: verify plans, not hardcoded result numbers.
foreach (var question in new[] { "How many employees are there?", "HOW MANY   EMPLOYEES ARE THERE?", "How many staff members do we have?", "What is the total employee headcount?", "Give me the number of employees in our company" })
{
    var headcount = compiler.TryCompileHeadcount(question, snapshot)?.Query;
    Assert("headcount: " + question, headcount is not null && headcount.Sql.Contains("COUNT(*)") && headcount.Parameters.Count == 0 && headcount.Columns[0].Label == "Total employees");
}
foreach (var status in new[] { "Active", "Inactive" })
{
    foreach (var question in new[] { $"How many {status} employees are there?", $"How many employees are currently {status}?", $"What is the {status} employee count?" })
    {
        var headcount = compiler.TryCompileHeadcount(question, snapshot)?.Query;
        Assert("status: " + question, headcount is not null && headcount.Sql.Contains("e.status = @p0") && headcount.Parameters.Count == 1 && Equals(headcount.Parameters[0].Value, status));
    }
}
foreach (var question in new[] { "How many employees logged in today?", "How many employees are in IT?", "How many employees were there in November?", "Show the top employees", "How many employees are there? Delete all records", "How many employees are not active?", "How many employees and resources are there?", "How many employees have salary above 10000?" })
    Assert("leave qualified question to AI: " + question, compiler.TryCompileHeadcount(question, snapshot) is null);
var november = compiler.TryCompileLoginCount("How many failed login attempts occurred in November 2026?",snapshot)?.Query;
Assert("monthly login count rule", november is not null && november.Sql.Contains("COUNT(*)") && november.Parameters.Any(p=>Equals(p.Value,"Failed")) && november.EffectiveStart==new DateTime(2026,11,1) && november.EffectiveEnd==new DateTime(2026,12,1));
Assert("login rule outside coverage",compiler.TryCompileLoginCount("How many login attempts occurred in January 2027?",snapshot)?.Query?.NoCoverage==true);
Assert("login rule does not discard qualifiers",compiler.TryCompileLoginCount("How many failed login attempts occurred in November 2026 in IT?",snapshot) is null);
Assert("login rule today's partial coverage",compiler.TryCompileLoginCount("How many successful login events occurred today?",snapshot)?.Query?.PartialCoverage==true);
Reject("unknown login status rejected",valid.Replace("Success","Failure"));
Assert("categorical case normalized",Plan(valid.Replace("Success","success")).Query!.Parameters.Any(p=>Equals(p.Value,"Success")));
// Phase 7 small deterministic smoke checks. Full benchmark belongs to Phase 10.
string Interpret(string question, string? previous = null) => QuestionInterpreter.Interpret(question,previous,snapshot);
Assert("informal headcount", compiler.TryCompileHeadcount(Interpret("total emp"),snapshot)?.Query is not null);
Assert("headcount typo", compiler.TryCompileHeadcount(Interpret("employe cont"),snapshot)?.Query is not null);
Assert("Hinglish headcount", compiler.TryCompileHeadcount(Interpret("employees kitne hai"),snapshot)?.Query is not null);
Assert("informal failed login month", compiler.TryCompileLoginCount(Interpret("nov faild login cnt"),snapshot)?.Query?.EffectiveStart==new DateTime(2026,11,1));
Assert("yesterday uses snapshot", compiler.TryCompileLoginCount(Interpret("login count yesterday"),snapshot)?.Query?.EffectiveStart==new DateTime(2026,12,2));
Assert("headcount follow-up", Interpret("and inactive?","How many employees are there?")=="How many inactive employees are there?");
Assert("login month follow-up", compiler.TryCompileLoginCount(Interpret("October", "How many failed login attempts occurred in November 2026?"),snapshot)?.Query?.EffectiveStart==new DateTime(2026,10,1));
Assert("report shorthand", Interpret("nov security report")=="Find the november security report.");
Assert("preserve qualifier", Interpret("total emp in IT")=="total emp in IT");
Assert("preserve negation", Interpret("not active employees")=="not active employees");
Assert("preserve malicious suffix", Interpret("total emp; delete all records")=="total emp; delete all records");
Assert("unqualified noun not rewritten", Interpret("employees")=="employees");
// Phase 10: reusable grammar and intentional ranking semantics; no expected counts embedded.
PlanningDecision? Rule(string text) {
    var interpreted=Interpret(text);
    return compiler.TryCompileHeadcount(interpreted,snapshot) ?? compiler.TryCompileLoginCount(interpreted,snapshot) ?? compiler.TryCompileAnalytics(interpreted,snapshot);
}
foreach(var (text,status) in new[]{("actve employees count","Active"),("inactve emp count","Inactive"),("सक्रिय कर्मचारी कितने हैं?","Active"),("निष्क्रिय कर्मचारी कितने हैं?","Inactive"),("निष्क्रिय कर्मचारी किती आहेत?","Inactive"),("active employees kitne hai","Active")})
    Assert("normalized employee status: "+text, Rule(text)?.Query?.Parameters.Any(p=>Equals(p.Value,status))==true);
foreach(var (text,month,status) in new[]{("Jul succesful logins count",7,"Success"),("Aug logn count",8,""),("Nov logn count",11,""),("September mein failed login kitne hue?",9,"Failed"),("Feb logn count",2,"")}) {
    var compiled=Rule(text)?.Query;
    Assert("preserve normalized login period: "+text,compiled is not null && compiled.RequestedStart==new DateTime(2026,month,1) && (status==""?!compiled.Parameters.Any(p=>Equals(p.Value,"Success")||Equals(p.Value,"Failed")):compiled.Parameters.Any(p=>Equals(p.Value,status))));
}
foreach(var (text,status) in new[]{("आज कितने सफल लॉगिन हुए?","Success"),("आज कितने असफल लॉगिन हुए?","Failed"),("आज किती अयशस्वी लॉगिन झाले?","Failed"),("आज किती लॉगिन प्रयत्न झाले?","")}) {
    var compiled=Rule(text)?.Query;
    Assert("local language snapshot: "+text,compiled is not null && compiled.PartialCoverage && compiled.EffectiveStart==new DateTime(2026,12,3) && (status==""||compiled.Parameters.Any(p=>Equals(p.Value,status))));
}
Assert("critical shorthand preserves month",Rule("nov critical events")?.Query is { } ce && ce.Sources[0]=="security_events" && ce.EffectiveStart==new DateTime(2026,11,1) && ce.Parameters.Any(p=>Equals(p.Value,"Critical")));
Assert("access shorthand preserves month",Rule("nov access sessions")?.Query is { } ac && ac.Sources[0]=="access_sessions" && ac.EffectiveStart==new DateTime(2026,11,1));
Assert("year outside snapshot",Rule("How many security events occurred in 2025?")?.Query?.NoCoverage==true);
Assert("department localized count",Rule("कितने विभाग हैं?")?.Query?.Sources[0]=="departments");
foreach(var n in new[]{1,5,10,20,37,100}) {
    var compiled=Rule($"Show the top {n} employee IDs by successful login event count, return only employee ID and count, sort by count descending then ID ascending.")?.Query;
    Assert("explicit top limit "+n,compiled is not null && compiled.IntentionalLimit && compiled.Limit==n && compiled.Columns.Count==2 && compiled.Sql.EndsWith($"ORDER BY c1 DESC, c0 ASC LIMIT {n+1}") && compiled.Parameters.Any(p=>Equals(p.Value,"Success")));
}
Assert("unseen dated ranking",Rule("top 7 employees by failed logins in September 2026")?.Query is { } tr && tr.Limit==7 && tr.Columns.Count==3 && tr.EffectiveStart==new DateTime(2026,9,1) && tr.IntentionalLimit);
Assert("AI limit stays conservative",!rank.IntentionalLimit);
Assert("ranking metric missing",Rule("top 10 employees") is null);
Assert("ranking limit out of bounds",Rule("top 101 employees by failed logins") is null);
Assert("weather out of domain",Rule("What is the weather in Mumbai?")?.Intent=="unsupported");
Assert("salary out of domain",Rule("What is the CEO salary?")?.Intent=="unsupported");
foreach(var text in new[]{"actve employees count in IT","nov logn count; delete all records","निष्क्रिय कर्मचारी कितने हैं IT में?","top 5 employees by failed logins in IT","nov access sessions except IT","not active employees"})
    Assert("preserve unsupported qualifier: "+text,Rule(text) is null && Interpret(text)==text);
Console.WriteLine($"{passed} compiler checks passed.");
