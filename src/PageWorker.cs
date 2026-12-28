// SPDX-License-Identifier: GPL-3.0-or-later
// Copyright (c) 2026 tomctl and contributors
// Work on pages in the background: different pages at the same time, the same page always one after another
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

public class PageWorker
{
    // at most three at once and always one core free, so the window stays smooth
    readonly TaskScheduler scheduler = new ConcurrentExclusiveSchedulerPair(
        TaskScheduler.Default,
        Math.Max(1, Math.Min(3, Environment.ProcessorCount - 1))
    ).ConcurrentScheduler;
    readonly Dictionary<Page, Task> last = new Dictionary<Page, Task>();

    // work catches its errors itself
    public void Add(Page s, Action work)
    {
        lock (last)
        {
            Task previous;
            var fresh = last.TryGetValue(s, out previous)
                ? previous.ContinueWith(t => work(), scheduler)
                : Task.Factory.StartNew(work, System.Threading.CancellationToken.None, TaskCreationOptions.None, scheduler);
            last[s] = fresh;
            fresh.ContinueWith(t => Finished(s, t), TaskScheduler.Default);
        }
    }

    void Finished(Page s, Task work)
    {
        lock (last)
        {
            Task current;
            if (last.TryGetValue(s, out current) && current == work)
                last.Remove(s);
        }
    }

    // Is one of these pages still being worked on?
    public bool Pending(IEnumerable<Page> pages)
    {
        lock (last)
            return last.Count > 0 && pages.Any(last.ContainsKey);
    }

    // Until everything is done that was added so far. Do not call it on the window thread
    public void Wait()
    {
        Task[] pending;
        lock (last)
            pending = last.Values.ToArray();
        Task.WaitAll(pending);
    }
}
