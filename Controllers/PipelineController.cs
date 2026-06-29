using System;
using System.Collections.Generic;
using System.Web.Mvc;
using RiscMvc.Models;
using System.Web;

namespace RiscMvc.Controllers
{
    public class PipelineController : Controller
    {
        const string SESSION_KEY = "PipelineState";
        const string SAMPLE_CODE =
            "; Demo: ALU, LOAD, STORE, JMP, hazard + forwarding\r\n" +
            "ADDI R1, R0, 10\r\n" +
            "ADDI R2, R0, 20\r\n" +
            "ADD  R3, R1, R2\r\n" +
            "ST   R3, 0(R0)\r\n" +
            "LD   R4, 0(R0)\r\n" +
            "ADD  R5, R4, R1\r\n" +
            "SUB  R6, R3, R1\r\n" +
            "AND  R7, R6, R2\r\n" +
            "JMP  4\r\n" +
            "ADDI R8, R0, 99\r\n" +
            "OR   R9, R7, R1";

        // ── GET /Pipeline ────────────────────────────────────────────────────
        [HttpGet]
        public ActionResult Index()
        {
            var vm = new PipelineViewModel
            {
                Code  = SAMPLE_CODE,
                State = null,
                Error = null
            };
            return View(vm);
        }

        // ── POST /Pipeline/Load ──────────────────────────────────────────────
        [HttpPost]
        public ActionResult Load(string code)
        {
            var lines   = (code ?? "").Replace("\r\n","\n").Split('\n');
            var program = new List<Instruction>();
            int addr    = 0x100;
            int lineNo  = 0;

            foreach (var line in lines)
            {
                lineNo++;
                var stripped = System.Text.RegularExpressions.Regex
                    .Replace(line, ";.*$", "").Trim();
                if (stripped == "") { addr += 4; continue; }
                var instr = InstructionParser.Parse(stripped, addr);
                if (instr == null)
                {
                    var errVm = new PipelineViewModel
                    {
                        Code  = code,
                        Error = $"Parse error on line {lineNo}: \"{line.Trim()}\"",
                        State = null
                    };
                    return View("Index", errVm);
                }
                program.Add(instr);
                addr += 4;
            }

            if (program.Count == 0)
            {
                return View("Index", new PipelineViewModel
                    { Code=code, Error="No instructions found.", State=null });
            }

            var state = new PipelineState { Pc = program[0].Addr, Program = program };
            Session[SESSION_KEY] = state;

            return View("Index", new PipelineViewModel
                { State=state, Code=code, ActiveTab="pipeline" });
        }

        // ── POST /Pipeline/Step ──────────────────────────────────────────────
        [HttpPost]
        public ActionResult Step(string code, string activeTab)
        {
            var state = Session[SESSION_KEY] as PipelineState;
            if (state == null)
                return RedirectToAction("Index");

            state = PipelineEngine.Step(state);
            Session[SESSION_KEY] = state;

            return View("Index", new PipelineViewModel
                { State=state, Code=code, ActiveTab=activeTab??"pipeline" });
        }

        // ── POST /Pipeline/Reset ─────────────────────────────────────────────
        [HttpPost]
        public ActionResult Reset(string code)
        {
            Session.Remove(SESSION_KEY);
            return View("Index", new PipelineViewModel
                { Code=code, State=null, Error=null });
        }
    }
}
