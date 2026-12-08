using StorybrewCommon.Storyboarding.Commands;
using StorybrewCommon.Storyboarding.CommandValues;

namespace StorybrewCommon.Storyboarding.Display
{
    public class CommandChannel<TValue>
        where TValue : struct, CommandValue
    {
        private readonly List<ITypedCommand<TValue>> commands = [];
        public IReadOnlyList<ITypedCommand<TValue>> Commands => commands;
        public bool HasOverlap { get; private set; }

        public virtual IEnumerable<CommandResult<TValue>> CommandResults => commands.Select(c => c.AsResult());

        public void Add(ITypedCommand<TValue> command)
        {
            if (command.EndTime < command.StartTime)
                throw new InvalidDataException($"'{command}' ends before it starts");

            findCommandIndex(command.StartTime, out int index);
            while (index < commands.Count)
            {
                if (commands[index].CompareTo(command) > 0)
                    break;

                index++;
            }

            HasOverlap |=
                (index > 0 && (int)Math.Round(command.StartTime) < (int)Math.Round(commands[index - 1].EndTime)) ||
                (index < commands.Count && (int)Math.Round(commands[index].StartTime) < (int)Math.Round(command.EndTime));

            commands.Insert(index, command);

            // Keep the running maximum of end times up to date: the values after the insertion point shift right,
            // and only need raising to the new end time until they already reach it (they never decrease)
            var newEndTime = command.EndTime;
            var previousMax = index > 0 ? maxEndTimes[index - 1] : double.NegativeInfinity;
            maxEndTimes.Insert(index, newEndTime > previousMax ? newEndTime : previousMax);
            for (var i = index + 1; i < maxEndTimes.Count; i++)
            {
                if (!(newEndTime > maxEndTimes[i]))
                    break;
                maxEndTimes[i] = newEndTime;
            }
        }

        // maxEndTimes[i] is the latest end time of commands[0..i], so overlapping channels can skip
        // every command that ended before a time instead of scanning them all.
        // Like the binary search on start times, it relies on commands not changing after they're added.
        private readonly List<double> maxEndTimes = [];

        /// <summary>
        /// The first index before <paramref name="endIndex"/> where a command may still be active at <paramref name="time"/>:
        /// every command before it has ended.
        /// </summary>
        private int firstPossiblyActiveIndex(double time, int endIndex)
        {
            var left = 0;
            var right = endIndex;
            while (left < right)
            {
                var middle = left + ((right - left) >> 1);
                if (maxEndTimes[middle] >= time)
                    right = middle;
                else left = middle + 1;
            }
            return left;
        }

        public ITypedCommand<TValue> CommandAtTime(double time)
        {
            if (commands.Count == 0)
                return null;

            if (!findCommandIndex(time, out int index) && index > 0)
                index--;

            if (HasOverlap)
            {
                // The earliest command that started before this one and hasn't ended yet has priority
                for (var i = firstPossiblyActiveIndex(time, index); i < index; i++)
                    if (commands[i].StartTime <= commands[index].StartTime && time <= commands[i].EndTime)
                    {
                        index = i;
                        break;
                    }
            }
            else if (index > 0 && (int)Math.Round(time) == (int)Math.Round(commands[index - 1].EndTime))
            {
                // Even with no overlap, the previous command might still be active
                // due to its end time being the same as this commands' start time
                index--;
            }

            return commands[index];
        }

        public virtual bool ResultAtTime(double time, out CommandResult<TValue> result)
        {
            var command = CommandAtTime(time);
            if (command == null)
            {
                result = default;
                return false;
            }

            result = command.AsResult();
            return true;
        }

        private bool findCommandIndex(double time, out int index)
        {
            var left = 0;
            var right = commands.Count - 1;
            while (left <= right)
            {
                index = left + ((right - left) >> 1);
                var commandTime = commands[index].StartTime;
                if (commandTime == time)
                    return true;
                else if (commandTime < time)
                    left = index + 1;
                else right = index - 1;
            }
            index = left;
            return false;
        }
    }
}
