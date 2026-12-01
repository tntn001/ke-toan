import { ActionIcon, Button, Drawer, Group, Stack, Text, Title, Tooltip } from '@mantine/core';
import { useDisclosure } from '@mantine/hooks';
import { IconBook2, IconHelpCircle } from '@tabler/icons-react';
import type { ReactNode } from 'react';
import { Link } from 'react-router-dom';
import { termsFor } from '../data/glossary';

/** Tiêu đề màn hình + nút Thuật ngữ (chỉ thuật ngữ của màn hình này) + nút Hướng dẫn. */
export function ScreenHeader({ title, screenId, help, actions }: {
  title: string; screenId: string; help?: string; actions?: ReactNode;
}) {
  const [opened, { open, close }] = useDisclosure(false);
  const terms = termsFor(screenId);
  return (
    <>
      <Group justify="space-between" mb="md" wrap="wrap">
        <Group gap="xs">
          <Title order={3}>{title}</Title>
          {terms.length > 0 && (
            <Button size="compact-sm" variant="light" leftSection={<IconBook2 size={14} />} onClick={open}>
              Thuật ngữ
            </Button>
          )}
          {help && (
            <Tooltip label="Hướng dẫn sử dụng màn hình này">
              <ActionIcon variant="subtle" component={Link} to={`/huong-dan/${help}`} aria-label="Hướng dẫn">
                <IconHelpCircle size={18} />
              </ActionIcon>
            </Tooltip>
          )}
        </Group>
        <Group gap="xs">{actions}</Group>
      </Group>
      <Drawer opened={opened} onClose={close} title={`Thuật ngữ: ${title}`} position="right" size="md">
        <Stack gap="md">
          {terms.map((t) => (
            <div key={t.term}>
              <Text fw={600}>{t.term}</Text>
              <Text size="sm" c="dimmed">{t.definition}</Text>
            </div>
          ))}
        </Stack>
      </Drawer>
    </>
  );
}
