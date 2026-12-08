using StorybrewCommon.Storyboarding.Commands;
using StorybrewCommon.Storyboarding.CommandValues;

namespace StorybrewCommon.Storyboarding.Display
{
    public interface CommandTimeline
    {
        bool HasCommands { get; }
        bool HasOverlap { get; }

        void Add(ICommand command);
        void StartGroup(LoopCommand loop);
        void StartGroup(TriggerCommand trigger);
        void EndGroup();
    }

    public class CommandTimeline<TValue> : CommandTimeline
        where TValue : struct, CommandValue
    {
        public TValue DefaultValue;
        public bool HasCommands => channels.Count > 0;
        public bool HasOverlap => channels.Any(c => c.HasOverlap);

        private readonly List<CommandChannel<TValue>> channels = [];

        private CommandChannel<TValue> defaultChannel;
        private CommandChannel<TValue> currentChannel;
        private Action groupEndAction;

        public CommandTimeline()
        {
        }
        public CommandTimeline(TValue defaultValue)
        {
            DefaultValue = defaultValue;
        }

        public void Add(ICommand command)
            => Add(command as Command<TValue>);

        public void Add(ITypedCommand<TValue> command)
        {
            if (command == null)
                return;

            if (currentChannel == null)
                channels.Add(currentChannel = defaultChannel = new CommandChannel<TValue>());

            currentChannel.Add(command);
        }

        public void StartGroup(LoopCommand loop)
        {
            if (groupEndAction != null)
                EndGroup();

            var loopChannel = new CommandChannelLoop<TValue>();
            currentChannel = loopChannel;
            groupEndAction = () =>
            {
                loopChannel.LoopCount = loop.LoopCount;
                loopChannel.LoopStartTime = loop.StartTime;
                loopChannel.LoopDuration = loop.CommandsDuration;
            };
        }

        public void StartGroup(TriggerCommand trigger)
        {
            if (groupEndAction != null)
                EndGroup();

            var triggerChannel = new CommandChannelTrigger<TValue>();
            currentChannel = triggerChannel;
            groupEndAction = () =>
            {
                triggerChannel.ListenStartTime = trigger.StartTime;
                triggerChannel.ListenEndTime = trigger.EndTime;
            };
        }

        public void EndGroup()
        {
            if (groupEndAction == null)
                return;

            if (currentChannel.Commands.Count > 0)
            {
                groupEndAction();
                channels.Add(currentChannel);
            }
            currentChannel = defaultChannel;
            groupEndAction = null;
        }

        public TValue ValueAtTime(double time)
        {
            var currentState = ResultState.NoCommand;
            var currentResult = default(CommandResult<TValue>);

            foreach (var channel in channels)
            {
                if (!channel.ResultAtTime(time, out var channelResult))
                    continue;

                var channelState = ResultState.CommandInPresent;
                if (time < channelResult.StartTime)
                    channelState = ResultState.CommandInFuture;
                else if (channelResult.EndTime < time)
                    channelState = ResultState.CommandInPast;

                switch (currentState)
                {
                    case ResultState.NoCommand:
                        currentResult = channelResult;
                        currentState = channelState;
                        break;

                    case ResultState.CommandInPresent:
                        // Only a present command starting earlier can take over (the state doesn't change)
                        if (channelState == ResultState.CommandInPresent && channelResult.IsBefore(currentResult))
                            currentResult = channelResult;
                        break;

                    case ResultState.CommandInFuture:
                        // Any previous or current command can take over; a future command that starts earlier can also take over
                        if (channelState != ResultState.CommandInFuture || channelState == ResultState.CommandInFuture && channelResult.IsBefore(currentResult))
                        {
                            currentResult = channelResult;
                            currentState = channelState;
                        }
                        break;

                    case ResultState.CommandInPast:
                        // An active command or a command ending later can take over
                        if (channelState == ResultState.CommandInPresent || channelState == ResultState.CommandInPast && currentResult.IsBefore(channelResult))
                        {
                            currentResult = channelResult;
                            currentState = channelState;
                        }
                        break;
                }
            }

            return currentState switch
            {
                ResultState.NoCommand => DefaultValue,
                _ => currentResult.ValueAtTime(time),
            };
        }

        // The edge searches visit results as if they were stably sorted by start time (ties keep the channel order),
        // without materializing and sorting them: they only need the first relevant result in that order.

        public bool FindStartEdge(Func<TValue, bool> isZero, Func<TValue, TValue, bool> isNoOp, out double startEdge)
        {
            // The first result that isn't a no-op, in ascending start time order, decides the edge
            var found = false;
            var first = default(CommandResult<TValue>);
            foreach (var channel in channels)
                foreach (var result in channel.CommandResults)
                {
                    if (found && result.StartTime.CompareTo(first.StartTime) >= 0)
                        continue;
                    if (isNoOp(result.StartValue, result.EndValue))
                        continue;

                    first = result;
                    found = true;
                }

            startEdge = double.MaxValue;
            if (found && isZero(first.StartValue))
            {
                startEdge = double.Min(startEdge, first.StartTime);
                return true;
            }
            return false;
        }

        public bool FindEndEdge(Func<TValue, bool> isZero, Func<TValue, TValue, bool> isNoOp, out double endEdge)
        {
            // The first result that isn't a no-op, in descending start time order, decides whether there is an edge
            var found = false;
            var last = default(CommandResult<TValue>);
            var lastIndex = -1;
            var index = 0;
            foreach (var channel in channels)
                foreach (var result in channel.CommandResults)
                {
                    if ((!found || result.StartTime.CompareTo(last.StartTime) > 0) && !isNoOp(result.StartValue, result.EndValue))
                    {
                        last = result;
                        lastIndex = index;
                        found = true;
                    }
                    index++;
                }

            endEdge = double.MinValue;
            if (!found || !isZero(last.EndValue))
                return false;

            endEdge = double.Max(endEdge, last.EndTime);

            // While we've found an end edge, an earlier overlapping command may delay it:
            // that is every result coming after it in descending start time order
            index = 0;
            foreach (var channel in channels)
                foreach (var result in channel.CommandResults)
                {
                    var order = result.StartTime.CompareTo(last.StartTime);
                    if (order < 0 || (order == 0 && index > lastIndex))
                        endEdge = double.Max(endEdge, result.EndTime);
                    index++;
                }
            return endEdge != double.MinValue;
        }

        private enum ResultState
        {
            NoCommand,
            CommandInPresent,
            CommandInFuture,
            CommandInPast,
        }
    }
}
