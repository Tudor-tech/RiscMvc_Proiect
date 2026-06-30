using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace RiscMvc.Models
{
    // ─── Enums & Instruction ────────────────────────────────────────────────
    public enum InstrType { NOP, ALU, LOAD, STORE, JMP }

    public class Instruction
    {
        public InstrType Type { get; set; } = InstrType.NOP;
        public string    Op   { get; set; } = "NOP";
        public string    Raw  { get; set; } = "NOP";
        public int?      Rd   { get; set; }
        public int?      Rs1  { get; set; }
        public int?      Rs2  { get; set; }
        public int       Imm  { get; set; }
        public int       Addr { get; set; }

        public bool IsNop => Type == InstrType.NOP;

        public static Instruction NOP => new Instruction
            { Type = InstrType.NOP, Op = "NOP", Raw = "NOP" };

        public Instruction Clone() => (Instruction)MemberwiseClone();
    }

    // ─── Latches ────────────────────────────────────────────────────────────
    public class IfIdLatch
    {
        public Instruction Instr { get; set; } = Instruction.NOP;
        public int         Pc    { get; set; }
        public IfIdLatch Clone() =>
            new IfIdLatch { Instr = Instr?.Clone(), Pc = Pc };
    }

    public class IdExLatch
    {
        public Instruction Instr   { get; set; } = Instruction.NOP;
        public int         Pc      { get; set; }
        public int         Rs1Val  { get; set; }
        public int         Rs2Val  { get; set; }
        public IdExLatch Clone() =>
            new IdExLatch { Instr=Instr?.Clone(), Pc=Pc, Rs1Val=Rs1Val, Rs2Val=Rs2Val };
    }

    public class ExMemLatch
    {
        public Instruction Instr     { get; set; } = Instruction.NOP;
        public int         Pc        { get; set; }
        public int         AluResult { get; set; }
        public int         Rs2Val    { get; set; }
        public ExMemLatch Clone() =>
            new ExMemLatch { Instr=Instr?.Clone(), Pc=Pc, AluResult=AluResult, Rs2Val=Rs2Val };
    }

    public class MemWbLatch
    {
        public Instruction Instr     { get; set; } = Instruction.NOP;
        public int         Pc        { get; set; }
        public int         AluResult { get; set; }
        public int         MemData   { get; set; }
        public MemWbLatch Clone() =>
            new MemWbLatch { Instr=Instr?.Clone(), Pc=Pc, AluResult=AluResult, MemData=MemData };
    }

    // ─── Log ────────────────────────────────────────────────────────────────
    public class LogEntry
    {
        public string Stage { get; set; }
        public string Msg   { get; set; }
        public string Kind  { get; set; }
    }

    public class CycleLog
    {
        public int             Cycle   { get; set; }
        public List<LogEntry>  Entries { get; set; } = new List<LogEntry>();
    }

    public class ForwardEvent
    {
        public string From { get; set; }
        public string To   { get; set; }
        public int    Reg  { get; set; }
        public int    Val  { get; set; }
    }

    // ─── Cache Simulator ────────────────────────────────────────────────────
    public class CacheSimulator
    {
        public int HitCount { get; set; } = 0;
        public int MissCount { get; set; } = 0;
        public int MaxLines { get; set; } = 4; 
        public List<int> Lines { get; set; } = new List<int>();

        public bool Access(int address)
        {
            if (Lines.Contains(address))
            {
                HitCount++;
                return true; // HIT
            }

            MissCount++;
            if (Lines.Count >= MaxLines)
            {
                // Algoritm de inlocuire RANDOM 
                var rnd = new Random();
                Lines.RemoveAt(rnd.Next(Lines.Count));
            }
            Lines.Add(address);
            return false; // MISS
        }

        public CacheSimulator Clone() => new CacheSimulator
        {
            HitCount = HitCount,
            MissCount = MissCount,
            MaxLines = MaxLines,
            Lines = new List<int>(Lines)
        };
    }

    // ─── Pipeline State ─────────────────────────────────────────────────────
    public class PipelineState
    {
        public const int REG_COUNT = 32;

        public int   Cycle { get; set; }
        public int   Pc    { get; set; }

        public int[]  Registers { get; set; } = new int[REG_COUNT];
        public bool[] RegDirty  { get; set; } = new bool[REG_COUNT];
        public Dictionary<int,int> Memory { get; set; } = new Dictionary<int,int>();

        public IfIdLatch  IfId  { get; set; } = new IfIdLatch();
        public IdExLatch  IdEx  { get; set; } = new IdExLatch();
        public ExMemLatch ExMem { get; set; } = new ExMemLatch();
        public MemWbLatch MemWb { get; set; } = new MemWbLatch();

        public List<ForwardEvent> Forwards    { get; set; } = new List<ForwardEvent>();
        public bool               Stall       { get; set; }
        public string             StallReason { get; set; } = "";
        public bool               BranchTaken { get; set; }
        public int                BranchTarget{ get; set; }

        public List<Instruction>  Program { get; set; } = new List<Instruction>();
        public List<CycleLog>     Log     { get; set; } = new List<CycleLog>();

        public CacheSimulator ICache { get; set; } = new CacheSimulator { MaxLines = 4 };
        public CacheSimulator DCache { get; set; } = new CacheSimulator { MaxLines = 4 };

        public PipelineState Clone()
        {
            return new PipelineState
            {
                Cycle        = Cycle,
                Pc           = Pc,
                Registers    = (int[]) Registers.Clone(),
                RegDirty     = (bool[])RegDirty.Clone(),
                Memory       = new Dictionary<int,int>(Memory),
                IfId         = IfId.Clone(),
                IdEx         = IdEx.Clone(),
                ExMem        = ExMem.Clone(),
                MemWb        = MemWb.Clone(),
                Forwards     = new List<ForwardEvent>(Forwards),
                Stall        = Stall,
                StallReason  = StallReason,
                BranchTaken  = BranchTaken,
                BranchTarget = BranchTarget,
                Program      = Program,           // shared read-only
                Log          = new List<CycleLog>(Log),
                ICache = ICache.Clone(),
                DCache = DCache.Clone(),
            };
        }
    }

    // ─── Parser ─────────────────────────────────────────────────────────────
    public static class InstructionParser
    {
        static readonly string[] AluOps = { "ADD","SUB","AND","OR","XOR" };

        public static Instruction Parse(string line, int addr)
        {
            string raw = Regex.Replace(line, ";.*$", "").Trim();
            if (raw == "" || raw.ToUpper() == "NOP")
                return new Instruction { Type=InstrType.NOP, Op="NOP",
                    Raw = raw==""?"NOP":raw, Addr=addr };

            string upper = Regex.Replace(raw.ToUpper().Replace(",", " "), @"\s+", " ").Trim();
            string[] parts = upper.Split(' ');
            string op = parts[0];

            if (AluOps.Contains(op))
            {
                int? rd=Reg(parts,1), rs1=Reg(parts,2), rs2=Reg(parts,3);
                if (rd==null||rs1==null||rs2==null) return null;
                return new Instruction { Type=InstrType.ALU, Op=op, Raw=raw,
                    Rd=rd, Rs1=rs1, Rs2=rs2, Addr=addr };
            }
            if (op == "ADDI")
            {
                int? rd=Reg(parts,1), rs1=Reg(parts,2);
                if (rd==null||rs1==null||parts.Length<4||
                    !int.TryParse(parts[3],out int imm)) return null;
                return new Instruction { Type=InstrType.ALU, Op="ADDI", Raw=raw,
                    Rd=rd, Rs1=rs1, Imm=imm, Addr=addr };
            }
            if (op == "LD")
            {
                int? rd=Reg(parts,1);
                if (rd==null||parts.Length<3) return null;
                var m = Regex.Match(parts[2], @"^(-?\d+)\(R(\d+)\)$");
                if (!m.Success) return null;
                int imm=int.Parse(m.Groups[1].Value), rs1=int.Parse(m.Groups[2].Value);
                if (rs1<0||rs1>=PipelineState.REG_COUNT) return null;
                return new Instruction { Type=InstrType.LOAD, Op="LD", Raw=raw,
                    Rd=rd, Rs1=rs1, Imm=imm, Addr=addr };
            }
            if (op == "ST")
            {
                int? rs2=Reg(parts,1);
                if (rs2==null||parts.Length<3) return null;
                var m = Regex.Match(parts[2], @"^(-?\d+)\(R(\d+)\)$");
                if (!m.Success) return null;
                int imm=int.Parse(m.Groups[1].Value), rs1=int.Parse(m.Groups[2].Value);
                if (rs1<0||rs1>=PipelineState.REG_COUNT) return null;
                return new Instruction { Type=InstrType.STORE, Op="ST", Raw=raw,
                    Rs1=rs1, Rs2=rs2, Imm=imm, Addr=addr };
            }
            if (op == "JMP")
            {
                if (parts.Length<2||!int.TryParse(parts[1],out int imm)) return null;
                return new Instruction { Type=InstrType.JMP, Op="JMP", Raw=raw,
                    Imm=imm, Addr=addr };
            }
            if (op == "BEQ")
            {
                int? rs1=Reg(parts,1), rs2=Reg(parts,2);
                if (rs1==null||rs2==null||parts.Length<4||
                    !int.TryParse(parts[3],out int imm)) return null;
                return new Instruction { Type=InstrType.JMP, Op="BEQ", Raw=raw,
                    Rs1=rs1, Rs2=rs2, Imm=imm, Addr=addr };
            }
            return null;
        }

        static int? Reg(string[] parts, int idx)
        {
            if (idx>=parts.Length) return null;
            var m = Regex.Match(parts[idx], @"^R(\d+)$");
            if (!m.Success) return null;
            int n = int.Parse(m.Groups[1].Value);
            return (n>=0 && n<PipelineState.REG_COUNT) ? n : (int?)null;
        }
    }

    // ─── Pipeline Engine ────────────────────────────────────────────────────
    public static class PipelineEngine
    {
        public static PipelineState Step(PipelineState prev)
        {
            var s   = prev.Clone();
            s.Cycle++;
            s.Forwards.Clear();
            var log = new CycleLog { Cycle = s.Cycle };

            // ── WB ──────────────────────────────────────────────────────────
            var wb = s.MemWb.Instr;
            if (wb != null && !wb.IsNop)
            {
                if (wb.Type == InstrType.ALU && wb.Rd.HasValue)
                {
                    s.Registers[wb.Rd.Value] = s.MemWb.AluResult;
                    s.RegDirty[wb.Rd.Value]  = false;
                    log.Entries.Add(new LogEntry { Stage="WB",
                        Msg=$"R{wb.Rd} ← {s.MemWb.AluResult}", Kind="write" });
                }
                if (wb.Type == InstrType.LOAD && wb.Rd.HasValue)
                {
                    s.Registers[wb.Rd.Value] = s.MemWb.MemData;
                    s.RegDirty[wb.Rd.Value]  = false;
                    log.Entries.Add(new LogEntry { Stage="WB",
                        Msg=$"R{wb.Rd} ← MEM[{s.MemWb.AluResult}] = {s.MemWb.MemData}", Kind="write" });
                }
            }

            // ── MEM ─────────────────────────────────────────────────────────
            var mem_i = s.ExMem.Instr;
            int memData = 0;
            if (mem_i != null && !mem_i.IsNop)
            {
                if (mem_i.Type == InstrType.LOAD || mem_i.Type == InstrType.STORE)
                {
                    int ma = s.ExMem.AluResult;
                    bool dHit = s.DCache.Access(ma); // --- APEL CACHE DE DATE ---
                    string cacheStatus = dHit ? "[D-CACHE HIT]" : "[D-CACHE MISS]";

                    if (mem_i.Type == InstrType.LOAD)
                    {
                        memData = s.Memory.TryGetValue(ma, out int mv) ? mv : 0;
                        log.Entries.Add(new LogEntry
                        {
                            Stage = "MEM",
                            Msg = $"{cacheStatus} Load MEM[{ma}] = {memData}",
                            Kind = "load"
                        });
                    }
                    if (mem_i.Type == InstrType.STORE)
                    {
                        s.Memory[ma] = s.ExMem.Rs2Val;
                        log.Entries.Add(new LogEntry
                        {
                            Stage = "MEM",
                            Msg = $"{cacheStatus} Store MEM[{ma}] ← {s.ExMem.Rs2Val}",
                            Kind = "store"
                        });
                    }
                }
            }
            s.MemWb = new MemWbLatch
            {
                Instr = mem_i,
                Pc = s.ExMem.Pc,
                AluResult = s.ExMem.AluResult,
                MemData = memData
            };

            // ── EX ──────────────────────────────────────────────────────────
            var ex_i      = s.IdEx.Instr;
            int aluResult = 0, exRs2Val = s.IdEx.Rs2Val;

            if (ex_i != null && !ex_i.IsNop)
            {
                int a = s.IdEx.Rs1Val, b = s.IdEx.Rs2Val;

                // Forward EX/MEM → EX
                var fxm = s.ExMem.Instr;
                if (fxm != null && fxm.Type == InstrType.ALU && fxm.Rd.HasValue)
                {
                    if (ex_i.Rs1.HasValue && ex_i.Rs1 == fxm.Rd)
                    {
                        a = s.ExMem.AluResult;
                        s.Forwards.Add(new ForwardEvent{From="EX/MEM",To="EX",Reg=ex_i.Rs1.Value,Val=a});
                        log.Entries.Add(new LogEntry{Stage="FWD",Msg=$"EX/MEM→EX: R{ex_i.Rs1}={a}",Kind="forward"});
                    }
                    if (ex_i.Rs2.HasValue && ex_i.Rs2 == fxm.Rd)
                    {
                        b = exRs2Val = s.ExMem.AluResult;
                        s.Forwards.Add(new ForwardEvent{From="EX/MEM",To="EX",Reg=ex_i.Rs2.Value,Val=b});
                        log.Entries.Add(new LogEntry{Stage="FWD",Msg=$"EX/MEM→EX: R{ex_i.Rs2}={b}",Kind="forward"});
                    }
                }
                // Forward MEM/WB → EX
                var fmw = s.MemWb.Instr;
                if (fmw != null && !fmw.IsNop)
                {
                    int mwbVal = fmw.Type==InstrType.LOAD ? s.MemWb.MemData : s.MemWb.AluResult;
                    int? mwbRd = (fmw.Type==InstrType.ALU||fmw.Type==InstrType.LOAD) ? fmw.Rd : null;
                    if (mwbRd.HasValue)
                    {
                        bool exMemCovers = fxm!=null && fxm.Type==InstrType.ALU && fxm.Rd==mwbRd;
                        if (ex_i.Rs1.HasValue && ex_i.Rs1==mwbRd && !exMemCovers)
                        {
                            a = mwbVal;
                            s.Forwards.Add(new ForwardEvent{From="MEM/WB",To="EX",Reg=ex_i.Rs1.Value,Val=a});
                            log.Entries.Add(new LogEntry{Stage="FWD",Msg=$"MEM/WB→EX: R{ex_i.Rs1}={a}",Kind="forward"});
                        }
                        if (ex_i.Rs2.HasValue && ex_i.Rs2==mwbRd && !exMemCovers)
                        {
                            b = exRs2Val = mwbVal;
                            s.Forwards.Add(new ForwardEvent{From="MEM/WB",To="EX",Reg=ex_i.Rs2.Value,Val=b});
                            log.Entries.Add(new LogEntry{Stage="FWD",Msg=$"MEM/WB→EX: R{ex_i.Rs2}={b}",Kind="forward"});
                        }
                    }
                }

                switch (ex_i.Type)
                {
                    case InstrType.ALU:
                        aluResult = ex_i.Op switch {
                            "ADD"  => a + b,
                            "SUB"  => a - b,
                            "AND"  => a & b,
                            "OR"   => a | b,
                            "XOR"  => a ^ b,
                            "ADDI" => a + ex_i.Imm,
                            _      => 0
                        };
                        log.Entries.Add(new LogEntry{Stage="EX",Msg=$"{ex_i.Raw} → {aluResult}",Kind="alu"});
                        break;
                    case InstrType.LOAD:
                    case InstrType.STORE:
                        aluResult = a + ex_i.Imm;
                        log.Entries.Add(new LogEntry{Stage="EX",
                            Msg=$"Addr = R{ex_i.Rs1}({a}) + {ex_i.Imm} = {aluResult}",Kind="alu"});
                        break;
                    case InstrType.JMP:
                        if (ex_i.Op == "JMP")
                        {
                            s.BranchTaken  = true;
                            s.BranchTarget = s.IdEx.Pc + ex_i.Imm;
                            log.Entries.Add(new LogEntry{Stage="EX",
                                Msg=$"JMP → PC=0x{s.BranchTarget:X}",Kind="branch"});
                        }
                        else if (ex_i.Op == "BEQ")
                        {
                            if (a == b) {
                                s.BranchTaken  = true;
                                s.BranchTarget = s.IdEx.Pc + ex_i.Imm;
                                log.Entries.Add(new LogEntry{Stage="EX",
                                    Msg=$"BEQ taken → PC=0x{s.BranchTarget:X}",Kind="branch"});
                            } else {
                                log.Entries.Add(new LogEntry{Stage="EX",
                                    Msg="BEQ not taken",Kind="alu"});
                            }
                        }
                        break;
                }
            }
            s.ExMem = new ExMemLatch { Instr=ex_i, Pc=s.IdEx.Pc,
                AluResult=aluResult, Rs2Val=exRs2Val };

            // ── ID ──────────────────────────────────────────────────────────
            var id_i = s.IfId.Instr;
            bool stallNow = false;

            if (id_i != null && !id_i.IsNop &&
                s.IdEx.Instr != null && s.IdEx.Instr.Type == InstrType.LOAD)
            {
                int? exRd = s.IdEx.Instr.Rd;
                if (exRd.HasValue && (id_i.Rs1 == exRd || id_i.Rs2 == exRd))
                {
                    stallNow = true;
                    s.Stall = true;
                    s.StallReason = $"Load-use hazard on R{exRd}";
                    log.Entries.Add(new LogEntry { Stage = "HAZ", Msg = s.StallReason, Kind = "hazard" });
                }
            }
            if (!stallNow) { s.Stall = false; s.StallReason = ""; }

            if (s.BranchTaken)
            {
                s.IfId = new IfIdLatch { Instr = Instruction.NOP };
                s.IdEx = new IdExLatch { Instr = Instruction.NOP };
                s.Pc = s.BranchTarget;
                s.BranchTaken = false;
                log.Entries.Add(new LogEntry
                {
                    Stage = "CTL",
                    Msg = $"Branch flush, PC←0x{s.Pc:X}",
                    Kind = "flush"
                });
            }
            else if (stallNow)
            {
                s.IdEx = new IdExLatch { Instr = Instruction.NOP, Pc = s.IfId.Pc };
                log.Entries.Add(new LogEntry { Stage = "IF", Msg = "Stall (Așteaptă operanzi)", Kind = "stall" });
            }
            else
            {
                int rs1v = 0, rs2v = 0;
                if (id_i != null && !id_i.IsNop)
                {
                    rs1v = id_i.Rs1.HasValue ? s.Registers[id_i.Rs1.Value] : 0;
                    rs2v = id_i.Rs2.HasValue ? s.Registers[id_i.Rs2.Value] : 0;
                    if (id_i.Rd.HasValue && id_i.Type != InstrType.STORE && id_i.Type != InstrType.JMP)
                        s.RegDirty[id_i.Rd.Value] = true;
                    log.Entries.Add(new LogEntry { Stage = "ID", Msg = $"Decode {id_i.Raw}", Kind = "decode" });
                }
                s.IdEx = new IdExLatch { Instr = id_i, Pc = s.IfId.Pc, Rs1Val = rs1v, Rs2Val = rs2v };

                // ── IF ───────────────────────────────────────────────────────
                int fetchIdx = s.Program.FindIndex(i => i.Addr == s.Pc);
                Instruction fetched = null;
                if (fetchIdx >= 0)
                {
                    fetched = s.Program[fetchIdx];
                    bool iHit = s.ICache.Access(s.Pc); // --- APEL CACHE INSTRUCTIUNI ---
                    string cacheStatus = iHit ? "[I-CACHE HIT]" : "[I-CACHE MISS]";

                    log.Entries.Add(new LogEntry
                    {
                        Stage = "IF",
                        Msg = $"{cacheStatus} Fetch [0x{s.Pc:X}] {fetched.Raw}",
                        Kind = "fetch"
                    });
                    s.Pc = fetchIdx + 1 < s.Program.Count
                        ? s.Program[fetchIdx + 1].Addr : s.Pc + 4;
                }
                s.IfId = new IfIdLatch { Instr = fetched ?? Instruction.NOP, Pc = s.Pc };
            }

            s.Log.Add(log);
            return s;
        }
    }

    // ─── View Model for the page ─────────────────────────────────────────────
    public class PipelineViewModel
    {
        public PipelineState State    { get; set; }
        public string        Error    { get; set; }
        public string        Code     { get; set; }
        public string        ActiveTab{ get; set; } = "pipeline";
    }
}
